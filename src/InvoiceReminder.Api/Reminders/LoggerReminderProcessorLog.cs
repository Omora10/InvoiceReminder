using InvoiceReminder.Application.Reminders;

namespace InvoiceReminder.Api.Reminders;

internal sealed class LoggerReminderProcessorLog(ILogger<ReminderProcessor> logger) : IReminderProcessorLog
{
    public void InvoiceFailed(string invoiceId, Exception exception) =>
        logger.LogError(exception, "Error inesperado al procesar la factura {InvoiceId}.", invoiceId);

    public void TransitionFailed(string invoiceId, Exception exception) =>
        logger.LogError(exception, "Correo enviado pero no se pudo actualizar el estado de la factura {InvoiceId}. Requiere revisión.", invoiceId);

    public void ReleaseLeaseFailed(string invoiceId, Exception exception) =>
        logger.LogWarning(exception, "No se pudo liberar el lease de la factura {InvoiceId}; vencerá solo.", invoiceId);

    public void HistoryWriteFailed(string invoiceId, Exception exception) =>
        logger.LogError(exception, "No se pudo guardar el historial de la factura {InvoiceId}.", invoiceId);
}
