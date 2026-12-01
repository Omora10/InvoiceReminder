namespace InvoiceReminder.Infrastructure.Persistence;

/// <summary>Normalización de fechas antes de guardarlas en MongoDB.</summary>
internal static class MongoDateTime
{
    /// <summary>
    /// Devuelve la fecha en UTC. Las fechas del dominio están en UTC, así que una fecha
    /// <see cref="DateTimeKind.Unspecified"/> se interpreta como UTC en lugar de desplazarla
    /// con la zona horaria local del servidor.
    /// </summary>
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}
