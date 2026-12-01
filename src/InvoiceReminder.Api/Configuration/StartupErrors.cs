using MongoDB.Driver;

namespace InvoiceReminder.Api.Configuration;

/// <summary>
/// Traduce los fallos típicos al arrancar (MongoDB inaccesible o credenciales incorrectas) a un
/// mensaje que dice la causa y cómo resolverla, en lugar de una traza de excepción.
/// </summary>
internal static class StartupErrors
{
    /// <returns>El mensaje para el usuario, o null si el error no es uno de los conocidos.</returns>
    public static string? Describe(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case MongoAuthenticationException:
                    return "MongoDB rechazó el usuario o la contraseña. MONGO_ROOT_PASSWORD solo se aplica la primera vez " +
                           "que Docker crea el volumen de datos: si la cambiaste después, o usas otra copia del repositorio " +
                           "con otro .env, usa la contraseña con la que se creó o recrea el volumen con " +
                           "'docker compose down -v' (borra los datos) y 'docker compose up -d --wait'.";

                case TimeoutException or MongoConnectionException:
                    return "No se pudo conectar a MongoDB. Abre Docker Desktop y ejecuta 'docker compose up -d --wait' " +
                           "desde la raíz del repositorio; comprueba también MONGO_PORT en el .env.";
            }
        }

        return null;
    }
}
