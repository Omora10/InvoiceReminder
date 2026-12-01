namespace InvoiceReminder.Application.Reminders;

/// <summary>
/// Registro de los errores del proceso de recordatorios. Application no depende de un framework
/// de logging; la API lo implementa con ILogger.
/// </summary>
public interface IReminderProcessorLog
{
    void InvoiceFailed(string invoiceId, Exception exception);

    void TransitionFailed(string invoiceId, Exception exception);

    void ReleaseLeaseFailed(string invoiceId, Exception exception);

    void HistoryWriteFailed(string invoiceId, Exception exception);
}
