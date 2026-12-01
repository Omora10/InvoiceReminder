namespace InvoiceReminder.Domain;

/// <summary>Tipos de correo de recordatorio.</summary>
public enum ReminderType
{
    /// <summary>Informa al cliente que su factura pasó a segundo recordatorio.</summary>
    SecondReminderNotice = 1,

    /// <summary>Informa al cliente que será desactivado.</summary>
    DeactivationNotice = 2,
}
