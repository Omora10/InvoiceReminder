namespace InvoiceReminder.Domain;

/// <summary>
/// Factura de un cliente. Es inmutable: el cambio de estado no se hace mutando la instancia,
/// sino con una actualización atómica y condicional en la persistencia, y solo después de
/// confirmar el envío del correo.
/// </summary>
/// <remarks>
/// No valida su contenido al construirse (por ejemplo, el formato del correo). Una factura con
/// datos defectuosos debe poder leerse y fallar de forma aislada al procesarla, sin impedir
/// que se lean o procesen las demás. Todas las fechas están en UTC.
/// </remarks>
public sealed record Invoice
{
    public required string Id { get; init; }
    public required string CustomerId { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerEmail { get; init; }
    public required string InvoiceNumber { get; init; }
    public required decimal Amount { get; init; }
    public required string Currency { get; init; }
    public required DateTime DueDate { get; init; }
    public required InvoiceStatus Status { get; init; }
    public required DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }

    /// <summary>Último recordatorio enviado con éxito; null si nunca se ha enviado uno.</summary>
    public LastReminder? LastReminder { get; init; }

    /// <summary>Indica que el registro es un dato de demostración.</summary>
    public bool IsDemo { get; init; }
}
