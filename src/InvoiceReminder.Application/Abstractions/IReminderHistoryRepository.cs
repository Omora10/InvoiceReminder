using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;

namespace InvoiceReminder.Application.Abstractions;

/// <summary>Historial de ejecuciones y del resultado de cada factura procesada.</summary>
public interface IReminderHistoryRepository
{
    /// <summary>Registra el inicio de una ejecución.</summary>
    Task CreateRunAsync(ProcessingRun run, CancellationToken cancellationToken);

    /// <summary>Marca una ejecución como terminada con sus totales.</summary>
    Task CompleteRunAsync(
        string runId,
        DateTime finishedAt,
        ProcessingSummary summary,
        CancellationToken cancellationToken);

    /// <summary>Registra el resultado del procesamiento de una factura.</summary>
    Task AddEntryAsync(ReminderHistoryEntry entry, CancellationToken cancellationToken);

    /// <summary>Ejecuciones más recientes primero.</summary>
    Task<IReadOnlyList<ProcessingRun>> GetRecentRunsAsync(int limit, CancellationToken cancellationToken);

    /// <returns>La ejecución, o null si no existe.</returns>
    Task<ProcessingRun?> GetRunAsync(string runId, CancellationToken cancellationToken);

    /// <summary>Resultados por factura de una ejecución, en orden de procesamiento.</summary>
    Task<IReadOnlyList<ReminderHistoryEntry>> GetEntriesByRunAsync(string runId, CancellationToken cancellationToken);

    /// <summary>Totales históricos de correos enviados y fallidos.</summary>
    Task<EmailCounts> GetEmailCountsAsync(CancellationToken cancellationToken);
}
