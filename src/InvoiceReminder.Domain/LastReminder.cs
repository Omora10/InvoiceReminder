namespace InvoiceReminder.Domain;

/// <summary>
/// Recordatorio enviado con éxito. Se guarda en la factura en la misma escritura atómica
/// que cambia su estado.
/// </summary>
/// <param name="Type">Tipo de correo enviado.</param>
/// <param name="FromStatus">Estado de la factura cuando se envió el correo.</param>
/// <param name="SentAt">Momento (UTC) en que el servidor SMTP aceptó el correo.</param>
public sealed record LastReminder(ReminderType Type, InvoiceStatus FromStatus, DateTime SentAt);
