using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Persistence.History;

/// <summary>Historial de ejecuciones y de resultados por factura en MongoDB.</summary>
/// <remarks>
/// Estas colecciones solo las escribe la aplicación, así que se usan documentos tipados.
/// Las entradas son de solo inserción: no se modifican una vez registradas.
/// </remarks>
internal sealed class MongoReminderHistoryRepository(IMongoDatabase database) : IReminderHistoryRepository
{
    private static readonly ReminderOutcome[] SentOutcomes = [ReminderOutcome.Sent, ReminderOutcome.SentButNotUpdated];

    private readonly IMongoCollection<ProcessingRunDocument> _runs =
        database.GetCollection<ProcessingRunDocument>(MongoCollectionNames.ProcessingRuns);

    private readonly IMongoCollection<ReminderHistoryEntryDocument> _entries =
        database.GetCollection<ReminderHistoryEntryDocument>(MongoCollectionNames.ReminderHistory);

    public Task CreateRunAsync(ProcessingRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentException.ThrowIfNullOrWhiteSpace(run.Id);

        return _runs.InsertOneAsync(ProcessingRunDocument.FromDomain(run), cancellationToken: cancellationToken);
    }

    public async Task CompleteRunAsync(
        string runId,
        DateTime finishedAt,
        ProcessingSummary summary,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        ArgumentNullException.ThrowIfNull(summary);

        var update = Builders<ProcessingRunDocument>.Update
            .Set(run => run.FinishedAt, MongoDateTime.ToUtc(finishedAt))
            .Set(run => run.Summary, ProcessingSummaryDocument.FromDomain(summary));

        var result = await _runs.UpdateOneAsync(run => run.Id == runId, update, cancellationToken: cancellationToken);
        if (result.MatchedCount == 0)
        {
            throw new InvalidOperationException($"No existe la ejecución '{runId}'.");
        }
    }

    public Task AddEntryAsync(ReminderHistoryEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);

        return _entries.InsertOneAsync(ReminderHistoryEntryDocument.FromDomain(entry), cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<ProcessingRun>> GetRecentRunsAsync(int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var documents = await _runs.Find(FilterDefinition<ProcessingRunDocument>.Empty)
            .SortByDescending(run => run.StartedAt)
            .ThenByDescending(run => run.Id)
            .Limit(limit)
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(document => document.ToDomain());
    }

    public async Task<ProcessingRun?> GetRunAsync(string runId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);

        var document = await _runs.Find(run => run.Id == runId).FirstOrDefaultAsync(cancellationToken);
        return document?.ToDomain();
    }

    public async Task<IReadOnlyList<ReminderHistoryEntry>> GetEntriesByRunAsync(string runId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);

        // processedAt da el orden de procesamiento; el _id desempata registros del mismo milisegundo.
        var documents = await _entries.Find(entry => entry.RunId == runId)
            .SortBy(entry => entry.ProcessedAt)
            .ThenBy(entry => entry.Id)
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(document => document.ToDomain());
    }

    public async Task<EmailCounts> GetEmailCountsAsync(CancellationToken cancellationToken)
    {
        var filter = Builders<ReminderHistoryEntryDocument>.Filter;

        var sent = await _entries.CountDocumentsAsync(
            filter.In(entry => entry.Outcome, SentOutcomes), cancellationToken: cancellationToken);

        var failed = await _entries.CountDocumentsAsync(
            filter.Eq(entry => entry.Outcome, ReminderOutcome.EmailFailed), cancellationToken: cancellationToken);

        return new EmailCounts(checked((int)sent), checked((int)failed));
    }
}
