using InvoiceReminder.Application.Models;

namespace InvoiceReminder.Application.Abstractions;

/// <summary>Envío de correos electrónicos.</summary>
public interface IEmailSender
{
    /// <summary>
    /// Envía el mensaje. Los fallos esperados (dirección inválida, servidor no disponible,
    /// rechazo o timeout) se devuelven como <see cref="EmailSendResult.Failure"/> y no como
    /// excepción. Solo propaga <see cref="OperationCanceledException"/> si se cancela la operación.
    /// </summary>
    /// <remarks>
    /// Éxito significa que el servidor SMTP aceptó el mensaje, no que llegó al buzón.
    /// Un timeout puede ser ambiguo: el servidor pudo haber aceptado el mensaje igualmente.
    /// </remarks>
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
