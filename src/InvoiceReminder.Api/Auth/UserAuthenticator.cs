using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using Microsoft.AspNetCore.Identity;

namespace InvoiceReminder.Api.Auth;

/// <summary>Verifica usuario y contraseña contra los usuarios guardados en MongoDB.</summary>
internal sealed class UserAuthenticator(IUserRepository users, IPasswordHasher<AppUser> hasher)
{
    // Hash de relleno: si el usuario no existe se verifica igualmente, para que el tiempo de
    // respuesta no revele qué nombres de usuario existen.
    private static readonly AppUser DummyUser = new("dummy", "dummy", string.Empty, DateTime.UnixEpoch);
    private readonly Lazy<string> _dummyHash = new(() => hasher.HashPassword(DummyUser, Guid.NewGuid().ToString()));

    public async Task<AppUser?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByUsernameAsync(username, cancellationToken);
        if (user is null)
        {
            hasher.VerifyHashedPassword(DummyUser, _dummyHash.Value, password);
            return null;
        }

        return hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed
            ? null
            : user;
    }

    public string HashPassword(AppUser user, string password) => hasher.HashPassword(user, password);
}
