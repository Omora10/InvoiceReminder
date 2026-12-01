using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void Resolves_persistence_services_from_configuration()
    {
        // Crear el cliente no abre conexiones: no hace falta un MongoDB en marcha.
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["MongoDb:ConnectionString"] = "mongodb://localhost:27017",
            ["MongoDb:DatabaseName"] = "invoice_reminder_di_test",
        });

        Assert.NotNull(provider.GetRequiredService<IInvoiceRepository>());
        Assert.NotNull(provider.GetRequiredService<IReminderHistoryRepository>());
        Assert.NotNull(provider.GetRequiredService<MongoIndexInitializer>());
        Assert.Equal("invoice_reminder_di_test", provider.GetRequiredService<IMongoDatabase>().DatabaseNamespace.DatabaseName);
        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
    }

    [Theory]
    [InlineData(null, "invoice_reminder", "MongoDb:ConnectionString")]
    [InlineData("mongodb://localhost:27017", "", "MongoDb:DatabaseName")]
    public void Rejects_incomplete_configuration(string? connectionString, string? databaseName, string expectedMessage)
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["MongoDb:ConnectionString"] = connectionString,
            ["MongoDb:DatabaseName"] = databaseName,
        });

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IMongoClient>());
        Assert.Contains(expectedMessage, exception.Message);
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddMongoPersistence(configuration);
        return services.BuildServiceProvider(validateScopes: true);
    }
}
