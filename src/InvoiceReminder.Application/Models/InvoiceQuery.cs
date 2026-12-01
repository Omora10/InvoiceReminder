namespace InvoiceReminder.Application.Models;

/// <summary>
/// Filtros de la búsqueda de facturas. Los valores null o vacíos no filtran.
/// Los límites de paginación se validan en la API.
/// </summary>
/// <param name="Status">Valor exacto del estado; permite filtrar también estados no reconocidos.</param>
/// <param name="InvoiceNumber">Texto contenido en el número de factura.</param>
/// <param name="Page">Página, empezando en 1.</param>
public sealed record InvoiceQuery(
    string? CustomerId,
    string? Status,
    string? InvoiceNumber,
    int Page,
    int PageSize)
{
    public const int MaxPageSize = 100;
}
