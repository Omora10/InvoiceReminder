namespace InvoiceReminder.Api.Configuration;

/// <summary>
/// En desarrollo, completa la configuración que falte a partir del archivo <c>.env</c> de la raíz del
/// repositorio (el mismo que usa docker-compose). Así la API arranca igual con F5 en Visual Studio,
/// con <c>dotnet run</c> o con scripts/run-api.ps1, sin copiar credenciales a ningún otro archivo.
/// </summary>
/// <remarks>
/// Nunca reemplaza un valor ya configurado (variables de entorno, user-secrets, appsettings) y no
/// hace nada fuera del entorno Development: en producción la configuración llega por el entorno.
/// </remarks>
internal static class DevelopmentDotEnv
{
    public const string FileName = ".env";

    public static void AddMissingSettings(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
        {
            return;
        }

        var path = FindUpwards(builder.Environment.ContentRootPath, FileName);
        if (path is null)
        {
            return;
        }

        var settings = ToSettings(Parse(File.ReadAllLines(path)))
            .Where(setting => string.IsNullOrEmpty(builder.Configuration[setting.Key]))
            .ToDictionary(setting => setting.Key, setting => (string?)setting.Value);

        builder.Configuration.AddInMemoryCollection(settings);
    }

    /// <summary>Lee líneas <c>CLAVE=valor</c>; ignora vacías, comentarios y líneas sin '='.</summary>
    internal static Dictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var separator = line.IndexOf('=');
            if (line.Length == 0 || line.StartsWith('#') || separator <= 0)
            {
                continue;
            }

            var value = line[(separator + 1)..].Trim();
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
            {
                value = value[1..^1];
            }

            values[line[..separator].Trim()] = value;
        }

        return values;
    }

    /// <summary>Traduce las variables del .env a las claves de configuración de la API.</summary>
    internal static Dictionary<string, string> ToSettings(IReadOnlyDictionary<string, string> env)
    {
        var settings = new Dictionary<string, string>(StringComparer.Ordinal);

        if (env.TryGetValue("MONGO_ROOT_USERNAME", out var user) && env.TryGetValue("MONGO_ROOT_PASSWORD", out var password)
            && user.Length > 0 && password.Length > 0)
        {
            var port = env.TryGetValue("MONGO_PORT", out var p) && p.Length > 0 ? p : "27017";
            settings["MongoDb:ConnectionString"] =
                $"mongodb://{Uri.EscapeDataString(user)}:{Uri.EscapeDataString(password)}@localhost:{port}/?authSource=admin";
        }

        Copy(env, "ADMIN_USERNAME", settings, "Auth:InitialAdmin:Username");
        Copy(env, "ADMIN_PASSWORD", settings, "Auth:InitialAdmin:Password");
        Copy(env, "MAILPIT_SMTP_PORT", settings, "Smtp:Port");
        return settings;
    }

    private static void Copy(IReadOnlyDictionary<string, string> env, string from, Dictionary<string, string> settings, string to)
    {
        if (env.TryGetValue(from, out var value) && value.Length > 0)
        {
            settings[to] = value;
        }
    }

    private static string? FindUpwards(string startDirectory, string fileName)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
