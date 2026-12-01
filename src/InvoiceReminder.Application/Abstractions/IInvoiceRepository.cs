using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;

namespace InvoiceReminder.Application.Abstractions;

/// <summary>
/// Acceso a las facturas. Las operaciones de lease y transición son atómicas por documento
/// y forman el control de concurrencia del proceso de recordatorios.
/// </summary>
public interface IInvoiceRepository
{
    /// <summary>
    /// Facturas cuyo estado está en <see cref="ReminderPolicy.ActionableStatuses"/>.
    /// </summary>
    Task<IReadOnlyList<Invoice>> GetReminderCandidatesAsync(CancellationToken cancellationToken);

    /// <summary>Búsqueda paginada con filtros opcionales para el dashboard.</summary>
    Task<PagedResult<Invoice>> SearchAsync(InvoiceQuery query, CancellationToken cancellationToken);

    /// <summary>Clientes distintos presentes en las facturas.</summary>
    Task<IReadOnlyList<CustomerSummary>> GetCustomersAsync(CancellationToken cancellationToken);

    /// <summary>Número de facturas por estado.</summary>
    Task<InvoiceStatusCounts> GetStatusCountsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Toma un lease exclusivo sobre la factura solo si sigue en <paramref name="expectedStatus"/>
    /// y no tiene un lease vigente de otro proceso.
    /// </summary>
    /// <returns>true si el lease se tomó; false si la factura cambió o la tiene otro proceso.</returns>
    Task<bool> TryAcquireLeaseAsync(
        string invoiceId,
        InvoiceStatus expectedStatus,
        string runId,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    /// <summary>
    /// En una sola escritura atómica: cambia el estado a <paramref name="nextStatus"/>, guarda
    /// <paramref name="reminder"/> y libera el lease. Solo se aplica si la factura sigue en
    /// <paramref name="expectedStatus"/> y el lease pertenece a <paramref name="runId"/>.
    /// Debe llamarse únicamente después de que el correo se envió con éxito.
    /// </summary>
    /// <returns>true si la transición se aplicó; false si no se cumplieron las condiciones.</returns>
    Task<bool> TryTransitionAsync(
        string invoiceId,
        string runId,
        InvoiceStatus expectedStatus,
        InvoiceStatus nextStatus,
        LastReminder reminder,
        CancellationToken cancellationToken);

    /// <summary>
    /// Libera el lease si pertenece a <paramref name="runId"/>, sin modificar el estado.
    /// Se usa cuando el envío falla.
    /// </summary>
    Task ReleaseLeaseAsync(string invoiceId, string runId, CancellationToken cancellationToken);
}
