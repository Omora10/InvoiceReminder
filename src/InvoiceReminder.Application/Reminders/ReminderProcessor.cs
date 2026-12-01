using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Domain;

namespace InvoiceReminder.Application.Reminders;

/// <summary>
/// Ejecuta el proceso de recordatorios: toma cada factura candidata con un lease, envía el correo
/// que corresponde según <see cref="ReminderPolicy"/> y solo si el envío tuvo éxito cambia el estado.
/// Cada factura se procesa de forma aislada: un fallo en una no detiene a las demás.
/// </summary>
/// <remarks>
/// <paramref name="leaseDuration"/> debe ser mayor que el tiempo máximo de un envío SMTP
/// (incluido su timeout); si no, otro proceso podría recuperar el lease durante el envío y
/// mandar el correo dos veces. La API lo valida al arrancar.
/// </remarks>
public sealed class ReminderProcessor(
    IInvoiceRepository invoices,
    IReminderHistoryRepository history,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    TimeSpan leaseDuration,
    IReminderProcessorLog log)
{
    public async Task<ProcessingRun> RunAsync(CancellationToken cancellationToken)
    {
        var run = new ProcessingRun
        {
            Id = Guid.NewGuid().ToString("N"),
            StartedAt = Now(),
        };
        await history.CreateRunAsync(run, cancellationToken);

        var candidates = await invoices.GetReminderCandidatesAsync(cancellationToken);
        var outcomes = new List<ReminderOutcome>(candidates.Count);

        foreach (var invoice in candidates)
        {
            // La consulta solo trae estados accionables; se vuelve a decidir por si cambian las reglas.
            if (ReminderPolicy.Decide(invoice.Status) is not { } decision)
            {
                continue;
            }

            var entry = await ProcessInvoiceAsync(run.Id, invoice, decision, cancellationToken);
            outcomes.Add(entry.Outcome);

            try
            {
                await history.AddEntryAsync(entry, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // El resultado ya ocurrió (el correo pudo haber salido); se cuenta en el resumen igualmente.
                log.HistoryWriteFailed(invoice.Id, ex);
            }
        }

        var finished = run with { FinishedAt = Now(), Summary = ProcessingSummary.FromOutcomes(outcomes) };
        await history.CompleteRunAsync(run.Id, finished.FinishedAt!.Value, finished.Summary, cancellationToken);
        return finished;
    }

    private async Task<ReminderHistoryEntry> ProcessInvoiceAsync(
        string runId,
        Invoice invoice,
        ReminderDecision decision,
        CancellationToken cancellationToken)
    {
        var leaseTaken = false;
        try
        {
            leaseTaken = await invoices.TryAcquireLeaseAsync(
                invoice.Id, invoice.Status, runId, leaseDuration, cancellationToken);
            if (!leaseTaken)
            {
                return Entry(runId, invoice, decision, ReminderOutcome.Conflict,
                    error: "Otro proceso tiene la factura o su estado cambió; no se envió correo.");
            }

            var message = ReminderEmailComposer.Compose(invoice, decision.Type);
            var result = await emailSender.SendAsync(message, cancellationToken);
            if (!result.Succeeded)
            {
                await ReleaseLeaseSafelyAsync(invoice.Id, runId);
                return Entry(runId, invoice, decision, ReminderOutcome.EmailFailed, error: result.ErrorMessage);
            }

            var reminder = new LastReminder(decision.Type, invoice.Status, Now());
            bool transitioned;
            try
            {
                transitioned = await invoices.TryTransitionAsync(
                    invoice.Id, runId, invoice.Status, decision.NextStatus, reminder, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // El correo ya salió pero no se pudo guardar el nuevo estado: requiere revisión.
                log.TransitionFailed(invoice.Id, ex);
                return Entry(runId, invoice, decision, ReminderOutcome.SentButNotUpdated,
                    error: "El correo se envió, pero no se pudo actualizar el estado.");
            }

            return transitioned
                ? Entry(runId, invoice, decision, ReminderOutcome.Sent, newStatus: decision.NextStatus)
                : Entry(runId, invoice, decision, ReminderOutcome.Conflict,
                    error: "El correo se envió, pero otro proceso modificó la factura; no se cambió el estado.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (leaseTaken)
            {
                await ReleaseLeaseSafelyAsync(invoice.Id, runId);
            }

            throw;
        }
        catch (Exception ex)
        {
            log.InvoiceFailed(invoice.Id, ex);
            if (leaseTaken)
            {
                await ReleaseLeaseSafelyAsync(invoice.Id, runId);
            }

            return Entry(runId, invoice, decision, ReminderOutcome.Error,
                error: $"Error inesperado ({ex.GetType().Name}).");
        }
    }

    /// <summary>
    /// Libera el lease sin propagar errores: si falla, el lease vence solo y la factura se
    /// puede reintentar en otra ejecución.
    /// </summary>
    private async Task ReleaseLeaseSafelyAsync(string invoiceId, string runId)
    {
        try
        {
            await invoices.ReleaseLeaseAsync(invoiceId, runId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            log.ReleaseLeaseFailed(invoiceId, ex);
        }
    }

    private ReminderHistoryEntry Entry(
        string runId,
        Invoice invoice,
        ReminderDecision decision,
        ReminderOutcome outcome,
        InvoiceStatus? newStatus = null,
        string? error = null) => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        RunId = runId,
        InvoiceId = invoice.Id,
        InvoiceNumber = invoice.InvoiceNumber,
        CustomerId = invoice.CustomerId,
        CustomerName = invoice.CustomerName,
        ReminderType = decision.Type,
        PreviousStatus = invoice.Status,
        NewStatus = newStatus,
        Outcome = outcome,
        ErrorMessage = error,
        ProcessedAt = Now(),
    };

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;
}
