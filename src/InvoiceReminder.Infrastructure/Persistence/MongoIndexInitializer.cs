using InvoiceReminder.Infrastructure.Persistence.History;
using InvoiceReminder.Infrastructure.Persistence.Invoices;
using InvoiceReminder.Infrastructure.Persistence.Users;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Persistence;

/// <summary>
/// Crea los índices que necesitan las consultas de los repositorios. Es idempotente: volver a
/// ejecutarlo con los mismos índices no cambia nada. Las operaciones por factura (lease y
/// transición) filtran por <c>_id</c> y usan el índice que MongoDB crea por defecto.
/// </summary>
public sealed class MongoIndexInitializer(IMongoDatabase database)
{
    public async Task EnsureIndexesAsync(CancellationToken cancellationToken)
    {
        var invoiceKeys = Builders<BsonDocument>.IndexKeys;
        await database.GetCollection<BsonDocument>(MongoCollectionNames.Invoices).Indexes.CreateManyAsync(
            [
                // Facturas candidatas (status $in) y filtro por estado del dashboard, ordenadas por vencimiento.
                new CreateIndexModel<BsonDocument>(
                    invoiceKeys.Ascending(InvoiceFields.Status).Ascending(InvoiceFields.DueDate),
                    new CreateIndexOptions { Name = "status_dueDate" }),

                // Filtro por cliente del dashboard, ordenado por vencimiento.
                new CreateIndexModel<BsonDocument>(
                    invoiceKeys.Ascending(InvoiceFields.CustomerId).Ascending(InvoiceFields.DueDate),
                    new CreateIndexOptions { Name = "customerId_dueDate" }),
            ],
            cancellationToken);

        await database.GetCollection<ProcessingRunDocument>(MongoCollectionNames.ProcessingRuns).Indexes.CreateOneAsync(
            // Ejecuciones más recientes primero.
            new CreateIndexModel<ProcessingRunDocument>(
                Builders<ProcessingRunDocument>.IndexKeys.Descending(run => run.StartedAt),
                new CreateIndexOptions { Name = "startedAt_desc" }),
            cancellationToken: cancellationToken);

        var entryKeys = Builders<ReminderHistoryEntryDocument>.IndexKeys;
        await database.GetCollection<ReminderHistoryEntryDocument>(MongoCollectionNames.ReminderHistory).Indexes.CreateManyAsync(
            [
                // Resultados de una ejecución en orden de procesamiento.
                new CreateIndexModel<ReminderHistoryEntryDocument>(
                    entryKeys.Ascending(entry => entry.RunId).Ascending(entry => entry.ProcessedAt),
                    new CreateIndexOptions { Name = "runId_processedAt" }),

                // Totales de correos: permite contar por resultado desde el índice, sin leer los documentos.
                new CreateIndexModel<ReminderHistoryEntryDocument>(
                    entryKeys.Ascending(entry => entry.Outcome),
                    new CreateIndexOptions { Name = "outcome" }),
            ],
            cancellationToken);

        await database.GetCollection<UserDocument>(MongoCollectionNames.Users).Indexes.CreateOneAsync(
            // Login por nombre de usuario; único para que no existan dos usuarios con el mismo nombre.
            new CreateIndexModel<UserDocument>(
                Builders<UserDocument>.IndexKeys.Ascending(user => user.NormalizedUsername),
                new CreateIndexOptions { Name = "normalizedUsername_unique", Unique = true }),
            cancellationToken: cancellationToken);
    }
}
