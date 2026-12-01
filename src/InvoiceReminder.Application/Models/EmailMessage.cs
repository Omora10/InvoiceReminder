namespace InvoiceReminder.Application.Models;

/// <summary>Correo listo para enviar, con versión HTML y texto plano.</summary>
public sealed record EmailMessage(
    string ToAddress,
    string ToName,
    string Subject,
    string HtmlBody,
    string TextBody);
