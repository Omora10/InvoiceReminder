using InvoiceReminder.Infrastructure.Tests.Support;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Tests;

/// <summary>Índices contra un MongoDB real.</summary>
public sealed class MongoIndexInitializerTests : IAsyncLifetime
{
    private MongoTestDatabase _db = null!;

    public Task InitializeAsync()
    {
        _db = new MongoTestDatabase();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [MongoFact]
    public async Task Creates_expected_indexes_and_is_idempotent()
    {
        await _db.IndexInitializer.EnsureIndexesAsync(CancellationToken.None);
        await _db.IndexInitializer.EnsureIndexesAsync(CancellationToken.None);

        Assert.Equal(
            ["_id_", "customerId_dueDate", "status_dueDate"],
            await IndexNamesAsync("invoices"));
        Assert.Equal(["_id_", "startedAt_desc"], await IndexNamesAsync("processing_runs"));
        Assert.Equal(["_id_", "outcome", "runId_processedAt"], await IndexNamesAsync("reminder_history"));
        Assert.Equal(["_id_", "normalizedUsername_unique"], await IndexNamesAsync("users"));

        var historyKeys = await IndexKeysAsync("reminder_history", "runId_processedAt");
        Assert.Equal(new BsonDocument { { "runId", 1 }, { "processedAt", 1 } }, historyKeys);
    }

    private async Task<string[]> IndexNamesAsync(string collection)
    {
        var indexes = await (await _db.Database.GetCollection<BsonDocument>(collection).Indexes.ListAsync()).ToListAsync();
        return indexes.Select(index => index["name"].AsString).Order(StringComparer.Ordinal).ToArray();
    }

    private async Task<BsonDocument> IndexKeysAsync(string collection, string name)
    {
        var indexes = await (await _db.Database.GetCollection<BsonDocument>(collection).Indexes.ListAsync()).ToListAsync();
        return indexes.Single(index => index["name"].AsString == name)["key"].AsBsonDocument;
    }
}
