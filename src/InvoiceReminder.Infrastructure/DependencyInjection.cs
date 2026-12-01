using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Infrastructure.Email;
using InvoiceReminder.Infrastructure.Persistence;
using InvoiceReminder.Infrastructure.Persistence.Users;
using InvoiceReminder.Infrastructure.Persistence.History;
using InvoiceReminder.Infrastructure.Persistence.Invoices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure;

/// <summary>Registro de los servicios de Infrastructure en el contenedor de dependencias.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registra la persistencia en MongoDB: opciones validadas, cliente, base de datos,
    /// repositorios e inicializador de índices. Todos son singleton porque el cliente de
    /// MongoDB es thread-safe y debe reutilizarse durante toda la vida de la aplicación.
    /// </summary>
    public static IServiceCollection AddMongoPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<MongoDbOptions>()
            .Bind(configuration.GetSection(MongoDbOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                "Falta MongoDb:ConnectionString. Defínelo con la variable de entorno MongoDb__ConnectionString.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.DatabaseName),
                "Falta MongoDb:DatabaseName.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<IMongoClient>(provider =>
        {
            var settings = MongoClientSettings.FromConnectionString(
                provider.GetRequiredService<IOptions<MongoDbOptions>>().Value.ConnectionString);

            // Si MongoDB no responde, fallar en 10 s con un error claro en lugar de esperar 30 s (valor por defecto).
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(10);
            return new MongoClient(settings);
        });

        services.AddSingleton(provider =>
            provider.GetRequiredService<IMongoClient>()
                .GetDatabase(provider.GetRequiredService<IOptions<MongoDbOptions>>().Value.DatabaseName));

        services.AddSingleton<IInvoiceRepository, MongoInvoiceRepository>();
        services.AddSingleton<IReminderHistoryRepository, MongoReminderHistoryRepository>();
        services.AddSingleton<IUserRepository, MongoUserRepository>();
        services.AddSingleton<MongoIndexInitializer>();

        return services;
    }

    /// <summary>Registra el envío de correos por SMTP con opciones validadas al arrancar.</summary>
    public static IServiceCollection AddSmtpEmailSender(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Host), "Falta Smtp:Host.")
            .Validate(options => options.Port is > 0 and <= 65535, "Smtp:Port no es válido.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.FromAddress), "Falta Smtp:FromAddress.")
            .Validate(options => options.Timeout > TimeSpan.Zero, "Smtp:Timeout debe ser mayor que cero.")
            .Validate(
                options => Enum.TryParse<MailKit.Security.SecureSocketOptions>(options.Security, true, out _),
                "Smtp:Security no es válido (None, Auto, SslOnConnect, StartTls o StartTlsWhenAvailable).")
            .ValidateOnStart();

        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        return services;
    }
}
