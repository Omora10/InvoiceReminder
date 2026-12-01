namespace InvoiceReminder.Infrastructure.Email;

/// <summary>
/// Servidor SMTP. Se lee de la sección <see cref="SectionName"/>. Usuario y contraseña son
/// opcionales (Mailpit en local no los usa) y, si se usan, deben venir de variables de entorno.
/// </summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 25;

    /// <summary>None, Auto, SslOnConnect, StartTls o StartTlsWhenAvailable.</summary>
    public string Security { get; set; } = "Auto";

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = string.Empty;

    /// <summary>Tiempo máximo de un envío completo (conexión, autenticación y envío).</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}
