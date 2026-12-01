namespace InvoiceReminder.Infrastructure.Persistence;

/// <summary>
/// Conexión a MongoDB. Se lee de la sección <see cref="SectionName"/> de la configuración.
/// La cadena de conexión puede incluir credenciales: debe venir de variables de entorno
/// (<c>MongoDb__ConnectionString</c>) y nunca versionarse en appsettings.
/// </summary>
public sealed class MongoDbOptions
{
    public const string SectionName = "MongoDb";

    public string ConnectionString { get; set; } = string.Empty;

    public string DatabaseName { get; set; } = string.Empty;
}
