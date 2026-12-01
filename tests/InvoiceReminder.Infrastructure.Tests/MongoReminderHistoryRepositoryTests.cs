using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;
using InvoiceReminder.Infrastructure.Tests.Support;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Tests;

/// <summary>Historial de ejecuciones contra un MongoDB real.</summary>
public sealed class MongoReminderHistoryRepositoryTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime Start = MongoTestDatabase.StartTime.UtcDateTime;

    private MongoTestDatabase _db = null!;

    public Task InitializeAsync()
    {
        _db = new MongoTestDatabase();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [MongoFact]
    public async Task Creates_and_completes_a_run()
    {
        var repository = _db.HistoryRepository;
        await repository.CreateRunAsync(new ProcessingRun { Id = "run-1", StartedAt = Start }, None);

        var started = await repository.GetRunAsync("run-1", None);
        Assert.Equal(new ProcessingRun { Id = "run-1", StartedAt = Start, Summary = ProcessingSummary.Empty }, started);

        var summary = new ProcessingSummary(6, 2, 1, 1, 1, 1);
        await repository.CompleteRunAsync("run-1", Start.AddMinutes(2), summary, None);

        var completed = await repository.GetRunAsync("run-1", None);
        Assert.Equal(new ProcessingRun { Id = "run-1", StartedAt = Start, FinishedAt = Start.AddMinutes(2), Summary = summary }, completed);
        Assert.Equal(DateTimeKind.Utc, completed!.StartedAt.Kind);
    }

    [MongoFact]
    public async Task Completing_missing_run_fails_and_missing_run_is_null()
    {
        var repository = _db.HistoryRepository;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.CompleteRunAsync("no-existe", Start, ProcessingSummary.Empty, None));
        Assert.Null(await repository.GetRunAsync("no-existe", None));
    }

    [MongoFact]
    public async Task Recent_runs_are_returned_newest_first_up_to_the_limit()
    {
        var repository = _db.HistoryRepository;
        foreach (var minutes in new[] { 0, 20, 10 })
        {
            await repository.CreateRunAsync(new ProcessingRun { Id = $"run-{minutes}", StartedAt = Start.AddMinutes(minutes) }, None);
        }

        var runs = await repository.GetRecentRunsAsync(2, None);

        Assert.Equal(["run-20", "run-10"], runs.Select(run => run.Id));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.GetRecentRunsAsync(0, None));
    }

    [MongoFact]
    public async Task Entries_of_a_run_are_returned_in_processing_order()
    {
        var repository = _db.HistoryRepository;
        var second = Entry("e-2", "run-1", ReminderOutcome.EmailFailed, Start.AddSeconds(2)) with
        {
            NewStatus = null,
            ErrorMessage = "El servidor SMTP no respondió.",
        };
        var first = Entry("e-1", "run-1", ReminderOutcome.Sent, Start.AddSeconds(1));

        await repository.AddEntryAsync(second, None);
        await repository.AddEntryAsync(first, None);
        await repository.AddEntryAsync(Entry("e-3", "run-2", ReminderOutcome.Sent, Start), None);

        var entries = await repository.GetEntriesByRunAsync("run-1", None);

        Assert.Equal([first, second], entries);
    }

    [MongoFact]
    public async Task Email_counts_include_sent_but_not_updated_as_sent()
    {
        var repository = _db.HistoryRepository;
        var outcomes = new[]
        {
            ReminderOutcome.Sent, ReminderOutcome.Sent, ReminderOutcome.SentButNotUpdated,
            ReminderOutcome.EmailFailed, ReminderOutcome.Conflict, ReminderOutcome.Error,
        };

        for (var i = 0; i < outcomes.Length; i++)
        {
            await repository.AddEntryAsync(Entry($"e-{i}", "run-1", outcomes[i], Start.AddSeconds(i)), None);
        }

        Assert.Equal(new EmailCounts(Sent: 3, Failed: 1), await repository.GetEmailCountsAsync(None));
    }

    [MongoFact]
    public async Task Unknown_fields_do_not_prevent_reading_history()
    {
        var repository = _db.HistoryRepository;
        await repository.CreateRunAsync(new ProcessingRun { Id = "run-1", StartedAt = Start }, None);
        var entry = Entry("e-1", "run-1", ReminderOutcome.Sent, Start);
        await repository.AddEntryAsync(entry, None);

        await _db.Database.GetCollection<BsonDocument>("processing_runs").UpdateOneAsync(
            new BsonDocument("_id", "run-1"),
            new BsonDocument("$set", new BsonDocument { { "campoNuevo", 1 }, { "summary.otroTotal", 7 } }));
        await _db.Database.GetCollection<BsonDocument>("reminder_history").UpdateOneAsync(
            new BsonDocument("_id", "e-1"),
            new BsonDocument("$set", new BsonDocument("campoNuevo", "x")));

        Assert.Equal("run-1", (await repository.GetRunAsync("run-1", None))!.Id);
        Assert.Equal(["run-1"], (await repository.GetRecentRunsAsync(10, None)).Select(run => run.Id));
        Assert.Equal([entry], await repository.GetEntriesByRunAsync("run-1", None));
    }

    private static ReminderHistoryEntry Entry(string id, string runId, ReminderOutcome outcome, DateTime processedAt) => new()
    {
        Id = id,
        RunId = runId,
        InvoiceId = "F1",
        InvoiceNumber = "FAC-001",
        CustomerId = "C-1",
        CustomerName = "Cliente Uno",
        ReminderType = ReminderType.SecondReminderNotice,
        PreviousStatus = InvoiceStatus.FirstReminder,
        NewStatus = InvoiceStatus.SecondReminder,
        Outcome = outcome,
        ProcessedAt = processedAt,
    };
}
