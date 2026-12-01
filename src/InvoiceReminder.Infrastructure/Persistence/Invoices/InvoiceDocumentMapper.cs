using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using InvoiceReminder.Domain;
using MongoDB.Bson;

namespace InvoiceReminder.Infrastructure.Persistence.Invoices;

/// <summary>
/// Conversión entre documentos de la colección de facturas y el dominio.
/// </summary>
/// <remarks>
/// La lectura es tolerante, como exige <see cref="Invoice"/>: un documento defectuoso no debe
/// impedir leer los demás. Los textos ausentes se leen como cadena vacía (por ejemplo, un correo
/// vacío fallará después, de forma aislada, al enviarse) y los estados desconocidos se conservan.
/// Solo invalidan el documento los campos sin los que no se puede construir la factura: <c>_id</c>,
/// importe y fechas obligatorias, o valores de tipo incompatible. Los mensajes de error nombran
/// el campo, nunca su valor, para no exponer datos personales en los logs.
/// </remarks>
internal static class InvoiceDocumentMapper
{
    public static bool TryToInvoice(
        BsonDocument document,
        [NotNullWhen(true)] out Invoice? invoice,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(document);

        try
        {
            invoice = ToInvoice(document);
            error = null;
            return true;
        }
        catch (FormatException ex)
        {
            invoice = null;
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Subdocumento que se guarda en <see cref="InvoiceFields.LastReminder"/>.</summary>
    public static BsonDocument ToBsonDocument(LastReminder reminder)
    {
        ArgumentNullException.ThrowIfNull(reminder);

        return new BsonDocument
        {
            { InvoiceFields.LastReminderType, reminder.Type.ToString() },
            { InvoiceFields.LastReminderFromStatus, reminder.FromStatus.Value },
            { InvoiceFields.LastReminderSentAt, MongoDateTime.ToUtc(reminder.SentAt) },
        };
    }

    /// <summary>Texto de un valor escalar (string, ObjectId o número), por ejemplo un _id.</summary>
    public static string ToText(BsonValue value, string field) => value switch
    {
        BsonString text => text.Value,
        BsonObjectId objectId => objectId.Value.ToString(),
        BsonInt32 or BsonInt64 or BsonDouble or BsonDecimal128 => value.ToString()!,
        _ => throw InvalidType(field, value),
    };

    private static Invoice ToInvoice(BsonDocument document) => new()
    {
        Id = ToText(GetRequired(document, InvoiceFields.Id), InvoiceFields.Id),
        CustomerId = GetText(document, InvoiceFields.CustomerId),
        CustomerName = GetText(document, InvoiceFields.CustomerName),
        CustomerEmail = GetText(document, InvoiceFields.CustomerEmail),
        InvoiceNumber = GetText(document, InvoiceFields.InvoiceNumber),
        Amount = GetDecimal(document, InvoiceFields.Amount),
        Currency = GetText(document, InvoiceFields.Currency),
        DueDate = ToDateTime(GetRequired(document, InvoiceFields.DueDate), InvoiceFields.DueDate),
        Status = new InvoiceStatus(GetText(document, InvoiceFields.Status)),
        CreatedAt = ToDateTime(GetRequired(document, InvoiceFields.CreatedAt), InvoiceFields.CreatedAt),
        UpdatedAt = GetOptionalDateTime(document, InvoiceFields.UpdatedAt),
        LastReminder = GetLastReminder(document),
        IsDemo = GetBoolean(document, InvoiceFields.IsDemo),
    };

    private static LastReminder? GetLastReminder(BsonDocument document)
    {
        if (!TryGetValue(document, InvoiceFields.LastReminder, out var value))
        {
            return null;
        }

        if (value is not BsonDocument reminder)
        {
            throw InvalidType(InvoiceFields.LastReminder, value);
        }

        const string typePath = InvoiceFields.LastReminder + "." + InvoiceFields.LastReminderType;
        const string sentAtPath = InvoiceFields.LastReminder + "." + InvoiceFields.LastReminderSentAt;

        var typeText = ToText(GetRequired(reminder, InvoiceFields.LastReminderType, typePath), typePath);
        if (!Enum.TryParse<ReminderType>(typeText, ignoreCase: false, out var type) || !Enum.IsDefined(type))
        {
            throw new FormatException($"El campo '{typePath}' no es un tipo de recordatorio conocido.");
        }

        return new LastReminder(
            type,
            new InvoiceStatus(GetText(reminder, InvoiceFields.LastReminderFromStatus)),
            ToDateTime(GetRequired(reminder, InvoiceFields.LastReminderSentAt, sentAtPath), sentAtPath));
    }

    private static bool TryGetValue(BsonDocument document, string field, [NotNullWhen(true)] out BsonValue? value)
    {
        if (document.TryGetValue(field, out var found) && !found.IsBsonNull)
        {
            value = found;
            return true;
        }

        value = null;
        return false;
    }

    private static BsonValue GetRequired(BsonDocument document, string field, string? path = null) =>
        TryGetValue(document, field, out var value)
            ? value
            : throw new FormatException($"Falta el campo obligatorio '{path ?? field}'.");

    private static string GetText(BsonDocument document, string field) =>
        TryGetValue(document, field, out var value) ? ToText(value, field) : string.Empty;

    private static bool GetBoolean(BsonDocument document, string field)
    {
        if (!TryGetValue(document, field, out var value))
        {
            return false;
        }

        return value is BsonBoolean boolean ? boolean.Value : throw InvalidType(field, value);
    }

    private static decimal GetDecimal(BsonDocument document, string field)
    {
        var value = GetRequired(document, field);
        try
        {
            return value switch
            {
                BsonDecimal128 number => Decimal128.ToDecimal(number.Value),
                BsonDouble number => (decimal)number.Value,
                BsonInt32 number => number.Value,
                BsonInt64 number => number.Value,
                BsonString text when decimal.TryParse(
                    text.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => throw InvalidType(field, value),
            };
        }
        catch (OverflowException)
        {
            throw new FormatException($"El campo '{field}' está fuera del rango admitido.");
        }
    }

    private static DateTime? GetOptionalDateTime(BsonDocument document, string field) =>
        TryGetValue(document, field, out var value) ? ToDateTime(value, field) : null;

    private static DateTime ToDateTime(BsonValue value, string field)
    {
        try
        {
            return value switch
            {
                BsonDateTime date => date.ToUniversalTime(),
                BsonString text when DateTime.TryParse(
                    text.Value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed) => parsed,
                _ => throw InvalidType(field, value),
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new FormatException($"El campo '{field}' está fuera del rango de fechas admitido.");
        }
    }

    private static FormatException InvalidType(string field, BsonValue value) =>
        new($"El campo '{field}' tiene un tipo no admitido ({value.BsonType}).");
}
