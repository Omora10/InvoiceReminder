using System.Text.RegularExpressions;

namespace InvoiceReminder.Api.Auth;

/// <summary>
/// Validación de la petición de login. Las mismas reglas se aplican en el formulario de Angular
/// (frontend/src/app/features/login/login.page.ts); el servidor nunca confía en el cliente.
/// </summary>
internal static partial class LoginRequestValidator
{
    public const int UsernameMaxLength = 50;
    public const int PasswordMinLength = 8;

    /// <summary>Límite para que una contraseña enorme no se use para consumir CPU en el hash.</summary>
    public const int PasswordMaxLength = 128;

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex UsernamePattern();

    /// <returns>Errores por campo; vacío si la petición es válida.</returns>
    public static Dictionary<string, string[]> Validate(AuthEndpoints.LoginRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            errors["username"] = ["El usuario es obligatorio."];
        }
        else if (request.Username.Length > UsernameMaxLength)
        {
            errors["username"] = [$"El usuario admite máximo {UsernameMaxLength} caracteres."];
        }
        else if (!UsernamePattern().IsMatch(request.Username))
        {
            errors["username"] = ["El usuario solo admite letras, números, punto, guion y guion bajo."];
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["La contraseña es obligatoria."];
        }
        else if (request.Password.Length is < PasswordMinLength or > PasswordMaxLength)
        {
            errors["password"] = [$"La contraseña debe tener entre {PasswordMinLength} y {PasswordMaxLength} caracteres."];
        }

        return errors;
    }
}
