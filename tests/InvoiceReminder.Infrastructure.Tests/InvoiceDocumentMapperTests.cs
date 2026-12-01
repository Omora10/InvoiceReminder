using InvoiceReminder.Domain;
using InvoiceReminder.Infrastructure.Persistence.Invoices;
using InvoiceReminder.Infrastructure.Tests.Support;
using MongoDB.Bson;

namespace InvoiceReminder.Infrastructure.Tests;

public class InvoiceDocumentMapperTests
{
    [Fact]
    public void Maps_complete_document()
    {
        var objectId = ObjectId.GenerateNewId();
        var sentAt = new DateTime(2026, 11, 1, 8, 30, 0, DateTimeKind.Utc);
        var document = InvoiceDocuments.Create(objectId, InvoiceStatus.SecondReminderValue);
        document["updatedAt"] = sentAt;
        document["isDemo"] = true;
        document["lastReminder"] = InvoiceDocumentMapper.ToBsonDocument(
            new LastReminder(ReminderType.SecondReminderNotice, InvoiceStatus.FirstReminder, sentAt));

        Assert.True(InvoiceDocumentMapper.TryToInvoice(document, out var invoice, out _));

        Assert.Equal(objectId.ToString(), invoice.Id);
        Assert.Equal("C-001", invoice.CustomerId);
        Assert.Equal("Cliente Uno", invoice.CustomerName);
        Assert.Equal("cliente@example.com", invoice.CustomerEmail);
        Assert.Equal("F-0001", invoice.InvoiceNumber);
        Assert.Equal(150.75m, invoice.Amount);
        Assert.Equal("USD", invoice.Currency);
        Assert.Equal(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), invoice.DueDate);
        Assert.Equal(DateTimeKind.Utc, invoice.DueDate.Kind);
        Assert.Equal(InvoiceStatus.SecondReminder, invoice.Status);
        Assert.Equal(sentAt, invoice.UpdatedAt);
        Assert.True(invoice.IsDemo);
        Assert.Equal(new LastReminder(ReminderType.SecondReminderNotice, InvoiceStatus.FirstReminder, sentAt), invoice.LastReminder);
    }

    [Fact]
    public void Tolerates_missing_optional_and_text_fields()
    {
        var document = InvoiceDocuments.Create("F1", InvoiceStatus.FirstReminderValue);
        document.Remove("customerEmail");
        document["customerName"] = BsonNull.Value;

        Assert.True(InvoiceDocumentMapper.TryToInvoice(document, out var invoice, out _));

        Assert.Equal(string.Empty, invoice.CustomerEmail);
        Assert.Equal(string.Empty, invoice.CustomerName);
        Assert.Null(invoice.UpdatedAt);
        Assert.Null(invoice.LastReminder);
        Assert.False(invoice.IsDemo);
    }

    [Fact]
    public void Preserves_unknown_and_missing_status()
    {
        var unknown = InvoiceDocuments.Create("F1", "PrimerRecordatorio");
        var missing = InvoiceDocuments.Create("F2", "x");
        missing.Remove("status");

        Assert.True(InvoiceDocumentMapper.TryToInvoice(unknown, out var unknownInvoice, out _));
        Assert.True(InvoiceDocumentMapper.TryToInvoice(missing, out var missingInvoice, out _));

        Assert.Equal("PrimerRecordatorio", unknownInvoice.Status.Value);
        Assert.NotEqual(InvoiceStatus.FirstReminder, unknownInvoice.Status);
        Assert.Equal(string.Empty, missingInvoice.Status.Value);
    }

    [Theory]
    [MemberData(nameof(NumericAmounts))]
    public void Reads_amount_from_numeric_types(BsonValue amount, decimal expected)
    {
        var document = InvoiceDocuments.Create("F1", InvoiceStatus.FirstReminderValue);
        document["amount"] = amount;

        Assert.True(InvoiceDocumentMapper.TryToInvoice(document, out var invoice, out _));
        Assert.Equal(expected, invoice.Amount);
    }

    public static TheoryData<BsonValue, decimal> NumericAmounts() => new()
    {
        { new BsonInt32(100), 100m },
        { new BsonInt64(250L), 250m },
        { new BsonDouble(99.5), 99.5m },
        { new BsonString("1234.56"), 1234.56m },
    };

    [Theory]
    [MemberData(nameof(InvalidDocuments))]
    public void Rejects_document_without_required_data(string field, BsonValue? value, string expectedField)
    {
        var document = InvoiceDocuments.Create("F1", InvoiceStatus.FirstReminderValue);
        if (value is null)
        {
            document.Remove(field);
        }
        else
        {
            document[field] = value;
        }

        Assert.False(InvoiceDocumentMapper.TryToInvoice(document, out var invoice, out var error));
        Assert.Null(invoice);
        Assert.Contains($"'{expectedField}'", error);
    }

    public static TheoryData<string, BsonValue?, string> InvalidDocuments() => new()
    {
        { "_id", null, "_id" },
        { "amount", null, "amount" },
        { "amount", new BsonString("no es un número"), "amount" },
        { "amount", new BsonDouble(double.NaN), "amount" },
        { "dueDate", null, "dueDate" },
        { "dueDate", new BsonBoolean(true), "dueDate" },
        { "createdAt", null, "createdAt" },
        { "customerEmail", new BsonDocument("a", 1), "customerEmail" },
        { "isDemo", new BsonString("true"), "isDemo" },
        { "lastReminder", new BsonDocument { { "type", "Desconocido" }, { "sentAt", DateTime.UtcNow } }, "lastReminder.type" },
        { "lastReminder", new BsonDocument("type", "DeactivationNotice"), "lastReminder.sentAt" },
    };

    [Fact]
    public void Error_message_does_not_include_field_value()
    {
        var document = InvoiceDocuments.Create("F1", InvoiceStatus.FirstReminderValue);
        document["customerEmail"] = new BsonArray { "secreto@example.com" };

        Assert.False(InvoiceDocumentMapper.TryToInvoice(document, out _, out var error));
        Assert.DoesNotContain("secreto", error);
    }

    [Fact]
    public void Writes_last_reminder_with_text_values_and_utc_date()
    {
        var unspecified = new DateTime(2026, 11, 1, 8, 30, 0, DateTimeKind.Unspecified);

        var document = InvoiceDocumentMapper.ToBsonDocument(
            new LastReminder(ReminderType.DeactivationNotice, InvoiceStatus.SecondReminder, unspecified));

        Assert.Equal("DeactivationNotice", document["type"].AsString);
        Assert.Equal(InvoiceStatus.SecondReminderValue, document["fromStatus"].AsString);
        Assert.Equal(new DateTime(2026, 11, 1, 8, 30, 0, DateTimeKind.Utc), document["sentAt"].ToUniversalTime());
    }
}
