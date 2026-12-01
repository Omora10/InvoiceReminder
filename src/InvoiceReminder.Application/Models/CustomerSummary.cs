namespace InvoiceReminder.Application.Models;

/// <summary>Cliente presente en las facturas, para el filtro del dashboard.</summary>
public sealed record CustomerSummary(string CustomerId, string CustomerName, int InvoiceCount);
