namespace InvoiceReminder.Domain;

/// <summary>
/// Estado de una factura. Conserva el valor original almacenado, incluso si no es un
/// estado conocido, para que las facturas con estados distintos se ignoren sin perder datos.
/// La comparación es exacta (ordinal, sensible a mayúsculas).
/// </summary>
public readonly record struct InvoiceStatus
{
    public const string FirstReminderValue = "primerrecordatorio";
    public const string SecondReminderValue = "segundorecordatorio";
    public const string DeactivatedValue = "desactivado";

    public static InvoiceStatus FirstReminder { get; } = new(FirstReminderValue);
    public static InvoiceStatus SecondReminder { get; } = new(SecondReminderValue);
    public static InvoiceStatus Deactivated { get; } = new(DeactivatedValue);

    private readonly string? _value;

    public InvoiceStatus(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
    }

    /// <summary>Valor tal como se almacena. Nunca es null (default(InvoiceStatus) equivale a "").</summary>
    public string Value => _value ?? string.Empty;

    public bool Equals(InvoiceStatus other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
