namespace InvoiceReminder.Infrastructure.Persistence.Invoices;

/// <summary>Nombres de los campos de los documentos de la colección de facturas.</summary>
internal static class InvoiceFields
{
    public const string Id = "_id";
    public const string CustomerId = "customerId";
    public const string CustomerName = "customerName";
    public const string CustomerEmail = "customerEmail";
    public const string InvoiceNumber = "invoiceNumber";
    public const string Amount = "amount";
    public const string Currency = "currency";
    public const string DueDate = "dueDate";
    public const string Status = "status";
    public const string CreatedAt = "createdAt";
    public const string UpdatedAt = "updatedAt";
    public const string IsDemo = "isDemo";

    /// <summary>Subdocumento con el último recordatorio enviado con éxito.</summary>
    public const string LastReminder = "lastReminder";
    public const string LastReminderType = "type";
    public const string LastReminderFromStatus = "fromStatus";
    public const string LastReminderSentAt = "sentAt";

    /// <summary>
    /// Subdocumento del lease de procesamiento. Es un detalle de persistencia: no forma parte
    /// de <see cref="Domain.Invoice"/>. Ausente o null significa que la factura está libre.
    /// </summary>
    public const string Lease = "lease";
    public const string LeaseRunId = "runId";
    public const string LeaseExpiresAt = "expiresAt";
    public const string LeaseRunIdPath = Lease + "." + LeaseRunId;
    public const string LeaseExpiresAtPath = Lease + "." + LeaseExpiresAt;
}
