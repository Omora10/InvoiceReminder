namespace InvoiceReminder.Application.Models;

/// <summary>Usuario del dashboard. Solo se guarda el hash de la contraseña, nunca el texto.</summary>
public sealed record AppUser(string Id, string Username, string PasswordHash, DateTime CreatedAt);
