using InvoiceReminder.Application.Models;

namespace InvoiceReminder.Application.Abstractions;

/// <summary>Usuarios que pueden iniciar sesión en el dashboard.</summary>
public interface IUserRepository
{
    /// <returns>El usuario, o null si no existe. La búsqueda no distingue mayúsculas.</returns>
    Task<AppUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken);

    /// <returns>true si se creó; false si ya existía un usuario con ese nombre.</returns>
    Task<bool> TryCreateAsync(AppUser user, CancellationToken cancellationToken);

    Task<long> CountAsync(CancellationToken cancellationToken);
}
