namespace InvoiceReminder.Infrastructure.Tests.Support;

/// <summary>
/// Prueba que necesita un MongoDB real. Se omite si no está definida la variable de entorno
/// <see cref="ConnectionStringVariable"/> con la cadena de conexión.
/// </summary>
public sealed class MongoFactAttribute : FactAttribute
{
    public const string ConnectionStringVariable = "INVOICEREMINDER_TEST_MONGODB";

    public MongoFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionStringVariable)))
        {
            Skip = $"Define {ConnectionStringVariable} con la cadena de conexión de un MongoDB de pruebas.";
        }
    }
}
