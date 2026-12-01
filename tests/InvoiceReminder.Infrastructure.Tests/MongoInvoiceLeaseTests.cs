using InvoiceReminder.Domain;
using InvoiceReminder.Infrastructure.Tests.Support;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Tests;

/// <summary>Lease y transiciones de estado contra un MongoDB real.</summary>
public sealed class MongoInvoiceLeaseTests : IAsyncLifetime
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ShortLease = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);
    private static readonly CancellationToken None = CancellationToken.None;

    private MongoTestDatabase _db = null!;

    public Task InitializeAsync()
    {
        _db = new MongoTestDatabase();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [MongoFact]
    public async Task Acquires_lease_when_status_matches_and_invoice_is_free()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var before = DateTime.UtcNow;

        Assert.True(await _db.InvoiceRepository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));

        // expiresAt se calcula con la hora del servidor; el contenedor comparte el reloj del equipo.
        var lease = (await GetAsync("F1"))["lease"].AsBsonDocument;
        Assert.Equal("run-a", lease["runId"].AsString);
        Assert.InRange(
            lease["expiresAt"].ToUniversalTime(),
            before + LeaseDuration - ClockTolerance,
            DateTime.UtcNow + LeaseDuration + ClockTolerance);
    }

    [MongoFact]
    public async Task Does_not_acquire_lease_when_status_changed()
    {
        await InsertAsync("F1", InvoiceStatus.SecondReminderValue);

        Assert.False(await _db.InvoiceRepository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
        Assert.False((await GetAsync("F1")).Contains("lease"));
    }

    [MongoFact]
    public async Task Does_not_acquire_lease_of_missing_invoice()
    {
        Assert.False(await _db.InvoiceRepository.TryAcquireLeaseAsync("no-existe", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
    }

    [MongoFact]
    public async Task Does_not_acquire_lease_held_by_other_run_until_it_expires()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", ShortLease, None);

        Assert.False(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-b", LeaseDuration, None));

        await Task.Delay(ShortLease + TimeSpan.FromMilliseconds(500));

        Assert.True(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-b", LeaseDuration, None));
        Assert.Equal("run-b", (await GetAsync("F1"))["lease"]["runId"].AsString);
    }

    [MongoFact]
    public async Task Lease_expiry_uses_database_clock_not_process_clock()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None);

        // Un proceso con el reloj adelantado un día no debe ver vencido un lease vigente.
        _db.Clock.Advance(TimeSpan.FromDays(1));

        Assert.False(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-b", LeaseDuration, None));
        Assert.Equal("run-a", (await GetAsync("F1"))["lease"]["runId"].AsString);
    }

    [MongoFact]
    public async Task Malformed_lease_is_treated_as_expired()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        await InsertAsync("F2", InvoiceStatus.FirstReminderValue);
        await _db.Invoices.UpdateOneAsync(
            new BsonDocument("_id", "F1"),
            new BsonDocument("$set", new BsonDocument("lease", new BsonDocument("runId", "run-perdido"))));
        await _db.Invoices.UpdateOneAsync(
            new BsonDocument("_id", "F2"),
            new BsonDocument("$set", new BsonDocument("lease", new BsonDocument { { "runId", "run-perdido" }, { "expiresAt", "mañana" } })));

        Assert.True(await _db.InvoiceRepository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
        Assert.True(await _db.InvoiceRepository.TryAcquireLeaseAsync("F2", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
        Assert.Equal("run-a", (await GetAsync("F1"))["lease"]["runId"].AsString);
        Assert.IsType<BsonDateTime>((await GetAsync("F2"))["lease"]["expiresAt"]);
    }

    [MongoFact]
    public async Task Run_id_is_stored_literally_even_if_it_looks_like_a_field_path()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);

        Assert.True(await _db.InvoiceRepository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "$status", LeaseDuration, None));

        Assert.Equal("$status", (await GetAsync("F1"))["lease"]["runId"].AsString);
    }

    [MongoFact]
    public async Task Original_run_cannot_transition_after_other_run_recovers_expired_lease()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", ShortLease, None);
        await Task.Delay(ShortLease + TimeSpan.FromMilliseconds(500));
        Assert.True(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-b", LeaseDuration, None));

        Assert.False(await repository.TryTransitionAsync(
            "F1", "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));

        var document = await GetAsync("F1");
        Assert.Equal(InvoiceStatus.FirstReminderValue, document["status"].AsString);
        Assert.Equal("run-b", document["lease"]["runId"].AsString);
    }

    [MongoFact]
    public async Task Run_can_transition_after_its_lease_expires_if_nobody_took_it()
    {
        // Es lo que define el contrato: la transición exige estado esperado y runId, no vigencia.
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", ShortLease, None);
        await Task.Delay(ShortLease + TimeSpan.FromMilliseconds(500));

        Assert.True(await repository.TryTransitionAsync(
            "F1", "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));
    }

    [MongoFact]
    public async Task Only_one_of_many_concurrent_transitions_is_applied()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() =>
            repository.TryTransitionAsync(
                "F1", "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None))));

        Assert.Single(results, applied => applied);
        Assert.Equal(InvoiceStatus.SecondReminderValue, (await GetAsync("F1"))["status"].AsString);
    }

    [MongoFact]
    public async Task Same_run_can_renew_its_lease()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;

        Assert.True(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
        Assert.True(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
    }

    [MongoFact]
    public async Task Only_one_of_many_concurrent_runs_acquires_the_lease()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;

        var results = await Task.WhenAll(Enumerable.Range(0, 25).Select(i => Task.Run(() =>
            repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, $"run-{i}", LeaseDuration, None))));

        Assert.Single(results, acquired => acquired);
    }

    [MongoFact]
    public async Task Works_with_object_id_identifiers()
    {
        var objectId = ObjectId.GenerateNewId();
        await _db.Invoices.InsertOneAsync(InvoiceDocuments.Create(objectId, InvoiceStatus.FirstReminderValue));
        var id = Assert.Single(await _db.InvoiceRepository.GetReminderCandidatesAsync(None)).Id;

        Assert.True(await _db.InvoiceRepository.TryAcquireLeaseAsync(id, InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None));
        Assert.True(await _db.InvoiceRepository.TryTransitionAsync(
            id, "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));

        Assert.Equal(InvoiceStatus.SecondReminderValue, (await _db.Invoices.Find(new BsonDocument("_id", objectId)).SingleAsync())["status"].AsString);
    }

    [MongoFact]
    public async Task Transition_updates_status_saves_reminder_and_releases_lease_atomically()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None);
        _db.Clock.Advance(TimeSpan.FromSeconds(3));

        Assert.True(await repository.TryTransitionAsync(
            "F1", "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));

        var document = await GetAsync("F1");
        Assert.Equal(InvoiceStatus.SecondReminderValue, document["status"].AsString);
        Assert.Equal("SecondReminderNotice", document["lastReminder"]["type"].AsString);
        Assert.Equal(InvoiceStatus.FirstReminderValue, document["lastReminder"]["fromStatus"].AsString);
        Assert.Equal((MongoTestDatabase.StartTime + TimeSpan.FromSeconds(3)).UtcDateTime, document["updatedAt"].ToUniversalTime());
        Assert.False(document.Contains("lease"));
    }

    [MongoFact]
    public async Task Transition_fails_when_lease_belongs_to_other_run_or_is_missing()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        await InsertAsync("F2", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None);

        Assert.False(await repository.TryTransitionAsync(
            "F1", "run-b", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));
        Assert.False(await repository.TryTransitionAsync(
            "F2", "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));

        Assert.Equal(InvoiceStatus.FirstReminderValue, (await GetAsync("F1"))["status"].AsString);
        Assert.Equal("run-a", (await GetAsync("F1"))["lease"]["runId"].AsString);
        Assert.Equal(InvoiceStatus.FirstReminderValue, (await GetAsync("F2"))["status"].AsString);
    }

    [MongoFact]
    public async Task Transition_fails_when_status_changed_after_lease()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None);

        // Otro proceso cambia el estado (por ejemplo, desde el sistema de facturación).
        await _db.Invoices.UpdateOneAsync(
            new BsonDocument("_id", "F1"),
            new BsonDocument("$set", new BsonDocument("status", InvoiceStatus.DeactivatedValue)));

        Assert.False(await repository.TryTransitionAsync(
            "F1", "run-a", InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder, Reminder(), None));
        Assert.Equal(InvoiceStatus.DeactivatedValue, (await GetAsync("F1"))["status"].AsString);
        Assert.False((await GetAsync("F1")).Contains("lastReminder"));
    }

    [MongoFact]
    public async Task Release_only_removes_lease_of_its_own_run_and_keeps_status()
    {
        await InsertAsync("F1", InvoiceStatus.FirstReminderValue);
        var repository = _db.InvoiceRepository;
        await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-a", LeaseDuration, None);

        await repository.ReleaseLeaseAsync("F1", "run-b", None);
        Assert.Equal("run-a", (await GetAsync("F1"))["lease"]["runId"].AsString);

        await repository.ReleaseLeaseAsync("F1", "run-a", None);
        var document = await GetAsync("F1");
        Assert.False(document.Contains("lease"));
        Assert.Equal(InvoiceStatus.FirstReminderValue, document["status"].AsString);

        Assert.True(await repository.TryAcquireLeaseAsync("F1", InvoiceStatus.FirstReminder, "run-b", LeaseDuration, None));
    }

    private static LastReminder Reminder() =>
        new(ReminderType.SecondReminderNotice, InvoiceStatus.FirstReminder, MongoTestDatabase.StartTime.UtcDateTime);

    private Task InsertAsync(string id, string status) =>
        _db.Invoices.InsertOneAsync(InvoiceDocuments.Create(id, status));

    private Task<BsonDocument> GetAsync(string id) =>
        _db.Invoices.Find(new BsonDocument("_id", id)).SingleAsync();
}
