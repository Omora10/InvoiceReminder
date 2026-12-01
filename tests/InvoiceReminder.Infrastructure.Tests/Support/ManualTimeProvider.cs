namespace InvoiceReminder.Infrastructure.Tests.Support;

/// <summary>Reloj controlado por la prueba, para simular el vencimiento de leases.</summary>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan duration) => _now += duration;
}
