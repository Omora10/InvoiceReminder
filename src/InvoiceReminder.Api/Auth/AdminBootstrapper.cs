using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using Microsoft.Extensions.Options;

namespace InvoiceReminder.Api.Auth;

/// <summary>Usuario administrador que se crea si la colección de usuarios está vacía.</summary>
public sealed class InitialAdminOptions
{
    public const string SectionName = "Auth:InitialAdmin";

    public string? Username { get; set; }

    /// <summary>Solo desde variables de entorno (<c>Auth__InitialAdmin__Password</c>), nunca en appsettings.</summary>
    public string? Password { get; set; }
}

internal static class AdminBootstrapper
{
    public const int MinPasswordLength = 8;

    /// <summary>
    /// Crea el primer usuario a partir de la configuración. No hace nada si ya existe algún usuario,
    /// así que cambiar la contraseña en la configuración después no modifica un usuario existente.
    /// </summary>
    public static async Task EnsureInitialAdminAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var users = services.GetRequiredService<IUserRepository>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AdminBootstrapper));

        if (await users.CountAsync(cancellationToken) > 0)
        {
            return;
        }

        var options = services.GetRequiredService<IOptions<InitialAdminOptions>>().Value;
        if (string.IsNullOrWhiteSpace(options.Username) || string.IsNullOrEmpty(options.Password))
        {
            logger.LogWarning(
                "No hay usuarios y no se configuró Auth:InitialAdmin; nadie podrá iniciar sesión. " +
                "Define Auth__InitialAdmin__Username y Auth__InitialAdmin__Password.");
            return;
        }

        if (options.Password.Length < MinPasswordLength)
        {
            throw new InvalidOperationException(
                $"Auth:InitialAdmin:Password debe tener al menos {MinPasswordLength} caracteres.");
        }

        var authenticator = services.GetRequiredService<UserAuthenticator>();
        var draft = new AppUser(Guid.NewGuid().ToString("N"), options.Username.Trim(), string.Empty, DateTime.UtcNow);
        var user = draft with { PasswordHash = authenticator.HashPassword(draft, options.Password) };

        if (await users.TryCreateAsync(user, cancellationToken))
        {
            logger.LogInformation("Se creó el usuario administrador inicial '{Username}'.", user.Username);
        }
    }
}
