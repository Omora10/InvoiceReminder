using System.Globalization;
using System.Net;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;

namespace InvoiceReminder.Application.Reminders;

/// <summary>Arma el correo de cada tipo de recordatorio a partir de la factura.</summary>
public static class ReminderEmailComposer
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public static EmailMessage Compose(Invoice invoice, ReminderType type)
    {
        ArgumentNullException.ThrowIfNull(invoice);

        var amount = $"{invoice.Amount.ToString("N2", Culture)} {invoice.Currency}";
        var dueDate = invoice.DueDate.ToString("dd/MM/yyyy", Culture);

        var (subject, paragraph) = type switch
        {
            ReminderType.SecondReminderNotice => (
                $"Segundo recordatorio de pago - Factura {invoice.InvoiceNumber}",
                $"Le recordamos por segunda vez que la factura {invoice.InvoiceNumber} por {amount}, " +
                $"con vencimiento el {dueDate}, sigue pendiente de pago. Por favor regularice el pago " +
                "lo antes posible para evitar la desactivación del servicio."),

            ReminderType.DeactivationNotice => (
                $"Aviso de desactivación - Factura {invoice.InvoiceNumber}",
                $"La factura {invoice.InvoiceNumber} por {amount}, con vencimiento el {dueDate}, " +
                "no ha sido pagada después de dos recordatorios. Su servicio será desactivado. " +
                "Si ya realizó el pago, comuníquese con nosotros."),

            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Tipo de recordatorio no soportado."),
        };

        var greeting = $"Estimado(a) {invoice.CustomerName}:";
        var text = $"{greeting}\n\n{paragraph}\n\nAtentamente,\nÁrea de cobranza";
        var html =
            $"<p>{WebUtility.HtmlEncode(greeting)}</p>" +
            $"<p>{WebUtility.HtmlEncode(paragraph)}</p>" +
            "<p>Atentamente,<br>Área de cobranza</p>";

        return new EmailMessage(invoice.CustomerEmail, invoice.CustomerName, subject, html, text);
    }
}
