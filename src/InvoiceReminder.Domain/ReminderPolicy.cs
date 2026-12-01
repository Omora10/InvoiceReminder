namespace InvoiceReminder.Domain;

/// <summary>
/// Reglas de transición de estados de los recordatorios. Es lógica pura: no conoce
/// MongoDB, SMTP, controladores ni la interfaz gráfica.
/// </summary>
public static class ReminderPolicy
{
    /// <summary>
    /// Estados que requieren enviar un recordatorio. Es la única fuente de verdad para
    /// consultar las facturas candidatas y debe coincidir con <see cref="Decide"/>.
    /// </summary>
    public static IReadOnlyList<InvoiceStatus> ActionableStatuses { get; } =
        [InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder];

    /// <summary>
    /// Decide qué hacer con una factura según su estado actual.
    /// </summary>
    /// <returns>
    /// La decisión de envío (reglas 1 y 2), o null si no se debe enviar correo ni cambiar
    /// el estado: factura desactivada (regla 3) o con otro estado (regla 4).
    /// </returns>
    public static ReminderDecision? Decide(InvoiceStatus current) => current.Value switch
    {
        InvoiceStatus.FirstReminderValue =>
            new ReminderDecision(ReminderType.SecondReminderNotice, InvoiceStatus.SecondReminder),

        InvoiceStatus.SecondReminderValue =>
            new ReminderDecision(ReminderType.DeactivationNotice, InvoiceStatus.Deactivated),

        _ => null,
    };
}
