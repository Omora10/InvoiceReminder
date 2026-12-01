namespace InvoiceReminder.Domain;

/// <summary>
/// Acción que exige una factura: qué correo enviar y a qué estado pasa si el envío tiene éxito.
/// </summary>
public sealed record ReminderDecision(ReminderType Type, InvoiceStatus NextStatus);
