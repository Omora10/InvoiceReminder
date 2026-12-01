using InvoiceReminder.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace InvoiceReminder.Api.Reminders;

/// <summary>Configuración del proceso de recordatorios (sección <see cref="SectionName"/>).</summary>
public sealed class ReminderOptions
{
    public const string SectionName = "Reminders";

    /// <summary>Tiempo que una ejecución retiene una factura mientras envía su correo.</summary>
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// Exige que el lease dure más que el timeout SMTP más un margen. Si no se cumple, la aplicación
/// no arranca, porque podría enviarse un correo duplicado.
/// </summary>
internal sealed class LeaseCoversSmtpTimeoutValidation(IOptions<SmtpOptions> smtp) : IValidateOptions<ReminderOptions>
{
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(30);

    public ValidateOptionsResult Validate(string? name, ReminderOptions options)
    {
        var minimum = smtp.Value.Timeout + Margin;
        return options.LeaseDuration > minimum
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"Reminders:LeaseDuration ({options.LeaseDuration}) debe ser mayor que Smtp:Timeout + {Margin.TotalSeconds:0} s ({minimum}).");
    }
}
