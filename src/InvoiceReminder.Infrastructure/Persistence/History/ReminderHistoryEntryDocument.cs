using InvoiceReminder.Domain;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace InvoiceReminder.Infrastructure.Persistence.History;

/// <summary>
/// Documento de la colección de historial. Los enums se guardan como texto para que los
/// registros de auditoría sean legibles y no dependan del valor numérico. Ignora campos
/// desconocidos para que un campo extra no impida leer el historial.
/// </summary>
[BsonIgnoreExtraElements]
internal sealed class ReminderHistoryEntryDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("runId")]
    public string RunId { get; set; } = string.Empty;

    [BsonElement("invoiceId")]
    public string InvoiceId { get; set; } = string.Empty;

    [BsonElement("invoiceNumber")]
    public string InvoiceNumber { get; set; } = string.Empty;

    [BsonElement("customerId")]
    public string CustomerId { get; set; } = string.Empty;

    [BsonElement("customerName")]
    public string CustomerName { get; set; } = string.Empty;

    [BsonElement("reminderType")]
    [BsonRepresentation(BsonType.String)]
    public ReminderType ReminderType { get; set; }

    [BsonElement("previousStatus")]
    public string PreviousStatus { get; set; } = string.Empty;

    [BsonElement("newStatus")]
    public string? NewStatus { get; set; }

    [BsonElement("outcome")]
    [BsonRepresentation(BsonType.String)]
    public ReminderOutcome Outcome { get; set; }

    [BsonElement("errorMessage")]
    public string? ErrorMessage { get; set; }

    [BsonElement("processedAt")]
    public DateTime ProcessedAt { get; set; }

    public static ReminderHistoryEntryDocument FromDomain(ReminderHistoryEntry entry) => new()
    {
        Id = entry.Id,
        RunId = entry.RunId,
        InvoiceId = entry.InvoiceId,
        InvoiceNumber = entry.InvoiceNumber,
        CustomerId = entry.CustomerId,
        CustomerName = entry.CustomerName,
        ReminderType = entry.ReminderType,
        PreviousStatus = entry.PreviousStatus.Value,
        NewStatus = entry.NewStatus?.Value,
        Outcome = entry.Outcome,
        ErrorMessage = entry.ErrorMessage,
        ProcessedAt = MongoDateTime.ToUtc(entry.ProcessedAt),
    };

    public ReminderHistoryEntry ToDomain() => new()
    {
        Id = Id,
        RunId = RunId,
        InvoiceId = InvoiceId,
        InvoiceNumber = InvoiceNumber,
        CustomerId = CustomerId,
        CustomerName = CustomerName,
        ReminderType = ReminderType,
        PreviousStatus = new InvoiceStatus(PreviousStatus),
        NewStatus = NewStatus is null ? null : new InvoiceStatus(NewStatus),
        Outcome = Outcome,
        ErrorMessage = ErrorMessage,
        ProcessedAt = ProcessedAt,
    };
}
