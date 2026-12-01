namespace InvoiceReminder.Domain;

/// <summary>
/// Una ejecución del proceso de recordatorios. Se registra al iniciar y se completa al
/// terminar; si FinishedAt es null, la ejecución sigue en curso o se interrumpió.
/// </summary>
public sealed record ProcessingRun
{
    public required string Id { get; init; }

    /// <summary>Inicio de la ejecución (UTC).</summary>
    public required DateTime StartedAt { get; init; }

    /// <summary>Fin de la ejecución (UTC); null mientras no haya terminado.</summary>
    public DateTime? FinishedAt { get; init; }

    public ProcessingSummary Summary { get; init; } = ProcessingSummary.Empty;
}
