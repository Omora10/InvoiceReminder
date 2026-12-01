using InvoiceReminder.Api.Reminders;
using InvoiceReminder.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace InvoiceReminder.Api.Tests;

/// <summary>
/// El lease debe durar más que el envío SMTP más lento; si no, otra ejecución podría recuperar
/// la factura durante el envío y mandar el correo dos veces.
/// </summary>
public sealed class LeaseCoversSmtpTimeoutValidationTests
{
    private static ValidateOptionsResult Validate(TimeSpan lease, TimeSpan smtpTimeout)
    {
        var validation = new LeaseCoversSmtpTimeoutValidation(Options.Create(new SmtpOptions { Timeout = smtpTimeout }));
        return validation.Validate(null, new ReminderOptions { LeaseDuration = lease });
    }

    [Fact]
    public void Accepts_lease_longer_than_timeout_plus_margin()
    {
        Assert.True(Validate(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(30)).Succeeded);
    }

    [Fact]
    public void Rejects_lease_equal_to_timeout_plus_margin()
    {
        var timeout = TimeSpan.FromSeconds(30);
        Assert.True(Validate(timeout + LeaseCoversSmtpTimeoutValidation.Margin, timeout).Failed);
    }

    [Fact]
    public void Rejects_lease_shorter_than_timeout()
    {
        var result = Validate(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30));
        Assert.True(result.Failed);
        Assert.Contains("Reminders:LeaseDuration", result.FailureMessage);
    }
}
