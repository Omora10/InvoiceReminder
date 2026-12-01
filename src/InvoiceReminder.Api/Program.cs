using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using InvoiceReminder.Api.Auth;
using InvoiceReminder.Api.Configuration;
using InvoiceReminder.Api.Endpoints;
using InvoiceReminder.Api.Reminders;
using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Application.Reminders;
using InvoiceReminder.Infrastructure;
using InvoiceReminder.Infrastructure.Email;
using InvoiceReminder.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// En desarrollo, toma del .env la conexión a MongoDB y el usuario admin si no vienen por otra vía (F5 en Visual Studio).
DevelopmentDotEnv.AddMissingSettings(builder);

// Persistencia, correo y proceso de recordatorios.
builder.Services.AddMongoPersistence(builder.Configuration);
builder.Services.AddSmtpEmailSender(builder.Configuration);

builder.Services.AddOptions<ReminderOptions>()
    .Bind(builder.Configuration.GetSection(ReminderOptions.SectionName))
    .Validate(options => options.LeaseDuration > TimeSpan.Zero, "Reminders:LeaseDuration debe ser mayor que cero.")
    .ValidateOnStart();

// Restricción de concurrencia: el lease debe durar más que el envío SMTP más lento posible,
// con margen; si no, otra ejecución podría recuperar la factura y enviar el correo dos veces.
builder.Services.AddSingleton<IValidateOptions<ReminderOptions>, LeaseCoversSmtpTimeoutValidation>();

builder.Services.AddSingleton<IReminderProcessorLog, LoggerReminderProcessorLog>();
builder.Services.AddSingleton<ReminderRunCoordinator>();
builder.Services.AddSingleton(provider => new ReminderProcessor(
    provider.GetRequiredService<IInvoiceRepository>(),
    provider.GetRequiredService<IReminderHistoryRepository>(),
    provider.GetRequiredService<IEmailSender>(),
    provider.GetRequiredService<TimeProvider>(),
    provider.GetRequiredService<IOptions<ReminderOptions>>().Value.LeaseDuration,
    provider.GetRequiredService<IReminderProcessorLog>()));

// Autenticación con cookie (la interfaz web se sirve desde el mismo origen).
builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddSingleton<UserAuthenticator>();
builder.Services.AddOptions<InitialAdminOptions>().Bind(builder.Configuration.GetSection(InitialAdminOptions.SectionName));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "InvoiceReminder.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict; // protege contra CSRF desde otros sitios
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;

        // Es una API: responder 401/403 en lugar de redirigir a una página de login.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

// Límite de intentos de login por IP para frenar ataques de fuerza bruta.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.LoginRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// Índices y usuario administrador inicial antes de aceptar peticiones.
try
{
    await app.Services.GetRequiredService<MongoIndexInitializer>().EnsureIndexesAsync(app.Lifetime.ApplicationStopping);
    await AdminBootstrapper.EnsureInitialAdminAsync(app.Services, app.Lifetime.ApplicationStopping);
}
catch (Exception ex) when (StartupErrors.Describe(ex) is { } help)
{
    // Error conocido (MongoDB apagado o credenciales incorrectas): se explica la causa y la solución.
    app.Logger.LogCritical("La API no puede arrancar. {Help}", help);
    Environment.ExitCode = 1;
    return;
}

if (!File.Exists(Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html")))
{
    app.Logger.LogWarning("La interfaz Angular no está compilada. Ejecuta: cd frontend; npm ci; npm run build");
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// La interfaz Angular (compilada en wwwroot) es pública: no contiene datos; todos pasan por /api con sesión.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAuthEndpoints();
app.MapDashboardEndpoints();
app.MapReminderEndpoints();

// Angular maneja sus propias rutas (/login, /): cualquier ruta desconocida devuelve index.html.
// Las rutas /api desconocidas sí responden 404 para no ocultar errores de la API.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();
