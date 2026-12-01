namespace InvoiceReminder.Domain;

/// <summary>Totales de una ejecución del proceso de recordatorios.</summary>
/// <param name="Evaluated">Facturas candidatas procesadas.</param>
public sealed record ProcessingSummary(
    int Evaluated,
    int Sent,
    int EmailFailed,
    int Conflicts,
    int SentButNotUpdated,
    int Errors)
{
    public static ProcessingSummary Empty { get; } = new(0, 0, 0, 0, 0, 0);

    /// <summary>Calcula los totales a partir del resultado de cada factura procesada.</summary>
    public static ProcessingSummary FromOutcomes(IReadOnlyCollection<ReminderOutcome> outcomes)
    {
        ArgumentNullException.ThrowIfNull(outcomes);

        return new ProcessingSummary(
            Evaluated: outcomes.Count,
            Sent: CountOf(outcomes, ReminderOutcome.Sent),
            EmailFailed: CountOf(outcomes, ReminderOutcome.EmailFailed),
            Conflicts: CountOf(outcomes, ReminderOutcome.Conflict),
            SentButNotUpdated: CountOf(outcomes, ReminderOutcome.SentButNotUpdated),
            Errors: CountOf(outcomes, ReminderOutcome.Error));
    }

    private static int CountOf(IEnumerable<ReminderOutcome> outcomes, ReminderOutcome outcome) =>
        outcomes.Count(o => o == outcome);
}
