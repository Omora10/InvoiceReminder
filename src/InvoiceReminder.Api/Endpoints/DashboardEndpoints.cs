using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;

namespace InvoiceReminder.Api.Endpoints;

/// <summary>Consultas del dashboard. Todas requieren sesión iniciada.</summary>
internal static class DashboardEndpoints
{
    public const int DefaultPageSize = 20;
    public const int MaxRunsLimit = 100;

    /// <summary>Mismo límite que el filtro de Angular (invoice-table.ts).</summary>
    public const int InvoiceNumberFilterMaxLength = 30;

    public sealed record LastReminderDto(ReminderType Type, string FromStatus, DateTime SentAt);

    public sealed record InvoiceDto(
        string Id,
        string InvoiceNumber,
        string CustomerId,
        string CustomerName,
        string CustomerEmail,
        decimal Amount,
        string Currency,
        DateTime DueDate,
        string Status,
        DateTime CreatedAt,
        DateTime? UpdatedAt,
        LastReminderDto? LastReminder,
        bool IsDemo);

    public sealed record SummaryDto(InvoiceStatusCounts Invoices, int Other, EmailCounts Emails);

    public sealed record HistoryEntryDto(
        string Id,
        string InvoiceId,
        string InvoiceNumber,
        string CustomerName,
        ReminderType ReminderType,
        string PreviousStatus,
        string? NewStatus,
        ReminderOutcome Outcome,
        string? ErrorMessage,
        DateTime ProcessedAt);

    public sealed record RunDetailDto(ProcessingRun Run, IReadOnlyList<HistoryEntryDto> Entries);

    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/summary", async (IInvoiceRepository invoices, IReminderHistoryRepository history, CancellationToken ct) =>
        {
            var counts = await invoices.GetStatusCountsAsync(ct);
            var emails = await history.GetEmailCountsAsync(ct);
            return Results.Ok(new SummaryDto(counts, counts.Other, emails));
        });

        api.MapGet("/customers", async (IInvoiceRepository invoices, CancellationToken ct) =>
            Results.Ok(await invoices.GetCustomersAsync(ct)));

        api.MapGet("/invoices", async (
            IInvoiceRepository invoices,
            CancellationToken ct,
            string? customerId,
            string? status,
            string? invoiceNumber,
            int page = 1,
            int pageSize = DefaultPageSize) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (page < 1 || pageSize < 1 || pageSize > InvoiceQuery.MaxPageSize)
            {
                errors["page"] = [$"page debe ser >= 1 y pageSize entre 1 y {InvoiceQuery.MaxPageSize}."];
            }
            if (invoiceNumber?.Length > InvoiceNumberFilterMaxLength)
            {
                errors["invoiceNumber"] = [$"El número de factura admite máximo {InvoiceNumberFilterMaxLength} caracteres."];
            }
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await invoices.SearchAsync(new InvoiceQuery(customerId, status, invoiceNumber, page, pageSize), ct);
            return Results.Ok(new PagedResult<InvoiceDto>(
                result.Items.Select(ToDto).ToList(), result.Page, result.PageSize, result.TotalCount));
        });

        api.MapGet("/runs", async (IReminderHistoryRepository history, CancellationToken ct, int limit = 20) =>
            Results.Ok(await history.GetRecentRunsAsync(Math.Clamp(limit, 1, MaxRunsLimit), ct)));

        api.MapGet("/runs/{runId}", async (string runId, IReminderHistoryRepository history, CancellationToken ct) =>
        {
            var run = await history.GetRunAsync(runId, ct);
            if (run is null)
            {
                return Results.NotFound();
            }

            var entries = await history.GetEntriesByRunAsync(runId, ct);
            return Results.Ok(new RunDetailDto(run, entries.Select(ToDto).ToList()));
        });
    }

    private static InvoiceDto ToDto(Invoice invoice) => new(
        invoice.Id,
        invoice.InvoiceNumber,
        invoice.CustomerId,
        invoice.CustomerName,
        invoice.CustomerEmail,
        invoice.Amount,
        invoice.Currency,
        invoice.DueDate,
        invoice.Status.Value,
        invoice.CreatedAt,
        invoice.UpdatedAt,
        invoice.LastReminder is { } reminder
            ? new LastReminderDto(reminder.Type, reminder.FromStatus.Value, reminder.SentAt)
            : null,
        invoice.IsDemo);

    private static HistoryEntryDto ToDto(ReminderHistoryEntry entry) => new(
        entry.Id,
        entry.InvoiceId,
        entry.InvoiceNumber,
        entry.CustomerName,
        entry.ReminderType,
        entry.PreviousStatus.Value,
        entry.NewStatus?.Value,
        entry.Outcome,
        entry.ErrorMessage,
        entry.ProcessedAt);
}
