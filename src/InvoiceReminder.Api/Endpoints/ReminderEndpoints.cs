using InvoiceReminder.Api.Reminders;

namespace InvoiceReminder.Api.Endpoints;

internal static class ReminderEndpoints
{
    public static void MapReminderEndpoints(this IEndpointRouteBuilder app)
    {
        // Ejecuta el proceso de recordatorios y devuelve el resumen de la ejecución.
        app.MapPost("/api/runs", async (ReminderRunCoordinator coordinator, IHostApplicationLifetime lifetime) =>
        {
            // Se usa el token de apagado de la aplicación y no el de la petición: si el usuario cierra
            // la pestaña, el proceso no debe cortarse a mitad de una factura.
            var run = await coordinator.TryRunAsync(lifetime.ApplicationStopping);
            return run is null
                ? Results.Problem("Ya hay una ejecución en curso.", statusCode: StatusCodes.Status409Conflict)
                : Results.Ok(run);
        })
        .RequireAuthorization();
    }
}
