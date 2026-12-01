namespace InvoiceReminder.Domain;

/// <summary>
/// Registro de auditoría del procesamiento de una factura en una ejecución.
/// No incluye el correo del cliente para no duplicar datos personales en el historial.
/// </summary>
public sealed record ReminderHistoryEntry
{
    public required string Id { get; init; }
    public required string RunId { get; init; }
    public required string InvoiceId { get; init; }
    public required string InvoiceNumber { get; init; }
    public required string CustomerId { get; init; }
    public required string CustomerName { get; init; }
    public required ReminderType ReminderType { get; init; }
    public required InvoiceStatus PreviousStatus { get; init; }

    /// <summary>Nuevo estado; null si el estado no cambió.</summary>
    public InvoiceStatus? NewStatus { get; init; }

    public required ReminderOutcome Outcome { get; init; }

    /// <summary>Descripción del error, sin datos sensibles; null si no aplica.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Momento (UTC) en que se registró el resultado.</summary>
    public required DateTime ProcessedAt { get; init; }
}
