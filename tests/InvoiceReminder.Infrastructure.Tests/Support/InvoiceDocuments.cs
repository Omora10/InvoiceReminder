using MongoDB.Bson;

namespace InvoiceReminder.Infrastructure.Tests.Support;

/// <summary>Documentos de factura tal como se guardan en MongoDB.</summary>
internal static class InvoiceDocuments
{
    public static BsonDocument Create(
        BsonValue id,
        string status,
        string customerId = "C-001",
        string customerName = "Cliente Uno",
        string invoiceNumber = "F-0001",
        DateTime? dueDate = null) =>
        new()
        {
            { "_id", id },
            { "customerId", customerId },
            { "customerName", customerName },
            { "customerEmail", "cliente@example.com" },
            { "invoiceNumber", invoiceNumber },
            { "amount", new BsonDecimal128(150.75m) },
            { "currency", "USD" },
            { "dueDate", dueDate ?? new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc) },
            { "status", status },
            { "createdAt", new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc) },
        };
}
