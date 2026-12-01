using InvoiceReminder.Application.Reminders;
using InvoiceReminder.Domain;

namespace InvoiceReminder.Api.Reminders;

/// <summary>
/// Evita que esta instancia de la API lance dos ejecuciones a la vez (por ejemplo, un doble clic).
/// Entre instancias distintas la protección la da el lease de cada factura.
/// </summary>
internal sealed class ReminderRunCoordinator(ReminderProcessor processor)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <returns>La ejecución terminada, o null si ya había una en curso.</returns>
    public async Task<ProcessingRun?> TryRunAsync(CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return null;
        }

        try
        {
            return await processor.RunAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
