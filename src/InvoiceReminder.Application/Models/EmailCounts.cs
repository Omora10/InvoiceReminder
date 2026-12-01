namespace InvoiceReminder.Application.Models;

/// <summary>Totales históricos de correos.</summary>
/// <param name="Sent">
/// Correos aceptados por el servidor SMTP: resultados Sent y SentButNotUpdated
/// (en ambos el correo salió, aunque en el segundo el estado no cambió).
/// </param>
/// <param name="Failed">Correos cuyo envío falló (resultado EmailFailed).</param>
public sealed record EmailCounts(int Sent, int Failed);
