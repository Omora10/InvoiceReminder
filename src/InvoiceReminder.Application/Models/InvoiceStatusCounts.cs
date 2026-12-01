namespace InvoiceReminder.Application.Models;

/// <summary>Número de facturas por estado.</summary>
public sealed record InvoiceStatusCounts(int Total, int FirstReminder, int SecondReminder, int Deactivated)
{
    /// <summary>Facturas con cualquier otro estado.</summary>
    public int Other => Total - FirstReminder - SecondReminder - Deactivated;
}
