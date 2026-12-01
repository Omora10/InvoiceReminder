using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;
using InvoiceReminder.Infrastructure.Tests.Support;
using MongoDB.Bson;

namespace InvoiceReminder.Infrastructure.Tests;

/// <summary>Consultas de facturas contra un MongoDB real.</summary>
public sealed class MongoInvoiceQueryTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;

    private MongoTestDatabase _db = null!;

    public Task InitializeAsync()
    {
        _db = new MongoTestDatabase();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [MongoFact]
    public async Task Candidates_include_only_actionable_statuses_and_skip_invalid_documents()
    {
        var broken = InvoiceDocuments.Create("F-broken", InvoiceStatus.FirstReminderValue);
        broken["amount"] = "no es un número";

        await _db.Invoices.InsertManyAsync(
        [
            InvoiceDocuments.Create("F-first", InvoiceStatus.FirstReminderValue, dueDate: Utc(2026, 10, 5)),
            InvoiceDocuments.Create("F-second", InvoiceStatus.SecondReminderValue, dueDate: Utc(2026, 10, 1)),
            InvoiceDocuments.Create("F-off", InvoiceStatus.DeactivatedValue),
            InvoiceDocuments.Create("F-other", "pagada"),
            InvoiceDocuments.Create("F-case", "PrimerRecordatorio"),
            broken,
        ]);

        var candidates = await _db.InvoiceRepository.GetReminderCandidatesAsync(None);

        Assert.Equal(["F-second", "F-first"], candidates.Select(invoice => invoice.Id));
    }

    [MongoFact]
    public async Task Search_filters_by_customer_status_and_invoice_number()
    {
        await _db.Invoices.InsertManyAsync(
        [
            InvoiceDocuments.Create("1", InvoiceStatus.FirstReminderValue, customerId: "C-1", invoiceNumber: "FAC-2026-001"),
            InvoiceDocuments.Create("2", InvoiceStatus.SecondReminderValue, customerId: "C-1", invoiceNumber: "FAC-2026-002"),
            InvoiceDocuments.Create("3", InvoiceStatus.FirstReminderValue, customerId: "C-2", invoiceNumber: "fac-2026-003"),
            InvoiceDocuments.Create("4", "pagada", customerId: "C-2", invoiceNumber: "NC(1).x"),
        ]);
        var repository = _db.InvoiceRepository;

        Assert.Equal(["1", "2"], await SearchIdsAsync(new InvoiceQuery("C-1", null, null, 1, 10)));
        Assert.Equal(["1", "3"], await SearchIdsAsync(new InvoiceQuery("", InvoiceStatus.FirstReminderValue, "", 1, 10)));
        Assert.Equal(["4"], await SearchIdsAsync(new InvoiceQuery(null, "pagada", null, 1, 10)));
        Assert.Equal(["3"], await SearchIdsAsync(new InvoiceQuery(null, null, "FAC-2026-003", 1, 10)));
        Assert.Equal(["1", "3"], await SearchIdsAsync(new InvoiceQuery(null, InvoiceStatus.FirstReminderValue, "2026", 1, 10)));

        // El texto se busca literalmente: los caracteres especiales de regex no se interpretan.
        Assert.Equal(["4"], await SearchIdsAsync(new InvoiceQuery(null, null, "(1).", 1, 10)));
        Assert.Empty(await SearchIdsAsync(new InvoiceQuery(null, null, ".*", 1, 10)));

        async Task<string[]> SearchIdsAsync(InvoiceQuery query) =>
            (await repository.SearchAsync(query, None)).Items.Select(invoice => invoice.Id).ToArray();
    }

    [MongoFact]
    public async Task Search_paginates_in_due_date_order_with_total_count()
    {
        await _db.Invoices.InsertManyAsync(Enumerable.Range(1, 5).Select(day =>
            InvoiceDocuments.Create($"F{day}", InvoiceStatus.FirstReminderValue, dueDate: Utc(2026, 10, 6 - day))));
        var repository = _db.InvoiceRepository;

        var page1 = await repository.SearchAsync(new InvoiceQuery(null, null, null, 1, 2), None);
        var page3 = await repository.SearchAsync(new InvoiceQuery(null, null, null, 3, 2), None);
        var beyond = await repository.SearchAsync(new InvoiceQuery(null, null, null, 9, 2), None);

        Assert.Equal(["F5", "F4"], page1.Items.Select(invoice => invoice.Id));
        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(["F1"], page3.Items.Select(invoice => invoice.Id));
        Assert.Empty(beyond.Items);
        Assert.Equal(5, beyond.TotalCount);
    }

    [MongoFact]
    public async Task Search_rejects_invalid_pagination()
    {
        var repository = _db.InvoiceRepository;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repository.SearchAsync(new InvoiceQuery(null, null, null, 0, 10), None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repository.SearchAsync(new InvoiceQuery(null, null, null, 1, InvoiceQuery.MaxPageSize + 1), None));
    }

    [MongoFact]
    public async Task Customers_are_grouped_with_their_invoice_count()
    {
        var withoutCustomer = InvoiceDocuments.Create("5", "pagada");
        withoutCustomer.Remove("customerId");

        await _db.Invoices.InsertManyAsync(
        [
            InvoiceDocuments.Create("1", InvoiceStatus.FirstReminderValue, customerId: "C-2", customerName: "Beta"),
            InvoiceDocuments.Create("2", InvoiceStatus.FirstReminderValue, customerId: "C-1", customerName: "Alfa"),
            InvoiceDocuments.Create("3", InvoiceStatus.SecondReminderValue, customerId: "C-2", customerName: "Beta"),
            InvoiceDocuments.Create("4", "pagada", customerId: "C-2", customerName: "Beta"),
            withoutCustomer,
        ]);

        var customers = await _db.InvoiceRepository.GetCustomersAsync(None);

        Assert.Equal(
            [new CustomerSummary("C-1", "Alfa", 1), new CustomerSummary("C-2", "Beta", 3)],
            customers);
    }

    [MongoFact]
    public async Task Status_counts_include_other_statuses()
    {
        await _db.Invoices.InsertManyAsync(
        [
            InvoiceDocuments.Create("1", InvoiceStatus.FirstReminderValue),
            InvoiceDocuments.Create("2", InvoiceStatus.FirstReminderValue),
            InvoiceDocuments.Create("3", InvoiceStatus.SecondReminderValue),
            InvoiceDocuments.Create("4", InvoiceStatus.DeactivatedValue),
            InvoiceDocuments.Create("5", "pagada"),
            InvoiceDocuments.Create("6", "PrimerRecordatorio"),
        ]);

        var counts = await _db.InvoiceRepository.GetStatusCountsAsync(None);

        Assert.Equal(new InvoiceStatusCounts(6, 2, 1, 1), counts);
        Assert.Equal(2, counts.Other);
    }

    [MongoFact]
    public async Task Queries_on_empty_collection_return_empty_results()
    {
        var repository = _db.InvoiceRepository;

        Assert.Empty(await repository.GetReminderCandidatesAsync(None));
        Assert.Empty(await repository.GetCustomersAsync(None));
        Assert.Equal(new InvoiceStatusCounts(0, 0, 0, 0), await repository.GetStatusCountsAsync(None));
        Assert.Equal(0, (await repository.SearchAsync(new InvoiceQuery(null, null, null, 1, 10), None)).TotalCount);
    }

    private static DateTime Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);
}
