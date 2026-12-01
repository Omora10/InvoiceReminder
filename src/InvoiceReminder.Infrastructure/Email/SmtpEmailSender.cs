using System.Net.Sockets;
using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace InvoiceReminder.Infrastructure.Email;

/// <summary>
/// Envío por SMTP con MailKit. Abre una conexión por correo: es simple y suficiente para el
/// volumen de un proceso de recordatorios. Los fallos esperados se devuelven como
/// <see cref="EmailSendResult.Failure"/> con un mensaje sin credenciales ni direcciones.
/// </summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _options = options.Value;

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!MailboxAddress.TryParse(message.ToAddress, out var to) || string.IsNullOrWhiteSpace(to.Address))
        {
            return EmailSendResult.Failure("La dirección de correo del cliente no es válida.");
        }

        to.Name = message.ToName;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        mime.To.Add(to);
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        // El timeout acota el envío completo, no solo cada operación de red.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.Timeout);

        using var client = new SmtpClient { Timeout = (int)_options.Timeout.TotalMilliseconds };
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port, ParseSecurity(_options.Security), timeout.Token);
            if (!string.IsNullOrEmpty(_options.Username))
            {
                await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, timeout.Token);
            }

            await client.SendAsync(mime, timeout.Token);
            await client.DisconnectAsync(quit: true, CancellationToken.None);
            return EmailSendResult.Success();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail("Se agotó el tiempo de espera del servidor SMTP.", null);
        }
        catch (AuthenticationException ex)
        {
            return Fail("El servidor SMTP rechazó las credenciales.", ex);
        }
        catch (SmtpCommandException ex)
        {
            return Fail($"El servidor SMTP rechazó el correo ({(int)ex.StatusCode}).", ex);
        }
        catch (Exception ex) when (ex is SocketException or IOException or SmtpProtocolException
                                       or ServiceNotConnectedException or SslHandshakeException)
        {
            return Fail("No se pudo conectar con el servidor SMTP.", ex);
        }
        catch (TimeoutException ex)
        {
            return Fail("Se agotó el tiempo de espera del servidor SMTP.", ex);
        }
    }

    private EmailSendResult Fail(string message, Exception? exception)
    {
        logger.LogWarning(exception, "Falló el envío SMTP: {Reason}", message);
        return EmailSendResult.Failure(message);
    }

    internal static SecureSocketOptions ParseSecurity(string value) =>
        Enum.TryParse<SecureSocketOptions>(value, ignoreCase: true, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"Smtp:Security no válido: '{value}'.");
}
