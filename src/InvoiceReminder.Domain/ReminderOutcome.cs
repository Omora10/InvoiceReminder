namespace InvoiceReminder.Domain;

/// <summary>Resultado del procesamiento de una factura dentro de una ejecución.</summary>
public enum ReminderOutcome
{
    /// <summary>El servidor SMTP aceptó el correo y el estado se actualizó.</summary>
    Sent = 1,

    /// <summary>El envío del correo falló; el estado se conservó.</summary>
    EmailFailed = 2,

    /// <summary>
    /// Otro proceso tenía la factura o la modificó; no se envió correo (o, si ya se había
    /// enviado, la transición no se aplicó para no sobrescribir el cambio ajeno).
    /// </summary>
    Conflict = 3,

    /// <summary>
    /// El correo fue aceptado, pero no se pudo actualizar el estado. Requiere revisión:
    /// una ejecución posterior podría reenviar el correo.
    /// </summary>
    SentButNotUpdated = 4,

    /// <summary>Error inesperado al procesar la factura; el estado se conservó.</summary>
    Error = 5,
}
