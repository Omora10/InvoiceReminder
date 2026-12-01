using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Tests.Support;

/// <summary>
/// Base de datos temporal y exclusiva de una prueba, configurada con el mismo registro de
/// dependencias que usará la aplicación. Se elimina al terminar la prueba.
/// </summary>
internal sealed class MongoTestDatabase : IAsyncDisposable
{
    public static readonly DateTimeOffset StartTime = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly ServiceProvider _provider;

    public MongoTestDatabase()
    {
        var connectionString = Environment.GetEnvironmentVariable(MongoFactAttribute.ConnectionStringVariable)
            ?? throw new InvalidOperationException($"Falta {MongoFactAttribute.ConnectionStringVariable}.");

        DatabaseName = $"invoice_reminder_tests_{Guid.NewGuid():N}";

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MongoDb:ConnectionString"] = connectionString,
                ["MongoDb:DatabaseName"] = DatabaseName,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddMongoPersistence(configuration);
        _provider = services.BuildServiceProvider(validateScopes: true);
    }

    public string DatabaseName { get; }

    public ManualTimeProvider Clock { get; } = new(StartTime);

    public IMongoDatabase Database => _provider.GetRequiredService<IMongoDatabase>();

    public IMongoCollection<BsonDocument> Invoices => Database.GetCollection<BsonDocument>("invoices");

    public IInvoiceRepository InvoiceRepository => _provider.GetRequiredService<IInvoiceRepository>();

    public IReminderHistoryRepository HistoryRepository => _provider.GetRequiredService<IReminderHistoryRepository>();

    public IUserRepository UserRepository => _provider.GetRequiredService<IUserRepository>();

    public MongoIndexInitializer IndexInitializer => _provider.GetRequiredService<MongoIndexInitializer>();

    public async ValueTask DisposeAsync()
    {
        await _provider.GetRequiredService<IMongoClient>().DropDatabaseAsync(DatabaseName);
        await _provider.DisposeAsync();
    }
}
