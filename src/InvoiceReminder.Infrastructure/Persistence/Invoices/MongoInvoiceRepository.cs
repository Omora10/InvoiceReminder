using System.Text.RegularExpressions;
using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Domain;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Persistence.Invoices;

/// <summary>
/// Facturas en MongoDB. Las facturas se leen como <see cref="BsonDocument"/> para que un documento
/// defectuoso se omita sin impedir leer los demás (ver <see cref="InvoiceDocumentMapper"/>).
/// </summary>
/// <remarks>
/// El lease y la transición de estado son una única operación <c>updateOne</c> con un filtro
/// condicional: MongoDB evalúa el filtro y aplica la actualización de forma atómica por documento,
/// así que si dos procesos compiten por la misma factura solo uno cumple el filtro.
/// No hay lectura previa ni transacciones: no hacen falta para operaciones sobre un solo documento.
/// El vencimiento del lease usa la hora del servidor de MongoDB; <see cref="TimeProvider"/> solo
/// se usa para <c>updatedAt</c>.
/// </remarks>
internal sealed class MongoInvoiceRepository(
    IMongoDatabase database,
    TimeProvider timeProvider,
    ILogger<MongoInvoiceRepository> logger) : IInvoiceRepository
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<BsonDocument> Update = Builders<BsonDocument>.Update;

    /// <summary>Vencimiento más antiguo primero; el _id desempata para que la paginación sea estable.</summary>
    private static readonly SortDefinition<BsonDocument> DefaultSort =
        Builders<BsonDocument>.Sort.Ascending(InvoiceFields.DueDate).Ascending(InvoiceFields.Id);

    private readonly IMongoCollection<BsonDocument> _invoices =
        database.GetCollection<BsonDocument>(MongoCollectionNames.Invoices);

    public async Task<IReadOnlyList<Invoice>> GetReminderCandidatesAsync(CancellationToken cancellationToken)
    {
        var actionableStatuses = ReminderPolicy.ActionableStatuses.Select(status => status.Value);
        var filter = Filter.In(InvoiceFields.Status, actionableStatuses);

        var documents = await _invoices.Find(filter).Sort(DefaultSort).ToListAsync(cancellationToken);
        return MapValid(documents);
    }

    public async Task<PagedResult<Invoice>> SearchAsync(InvoiceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.PageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(query.PageSize, InvoiceQuery.MaxPageSize);

        var filter = BuildSearchFilter(query);
        var totalCount = await _invoices.CountDocumentsAsync(filter, cancellationToken: cancellationToken);

        var skip = (long)(query.Page - 1) * query.PageSize;
        if (skip >= totalCount || skip > int.MaxValue)
        {
            return new PagedResult<Invoice>([], query.Page, query.PageSize, totalCount);
        }

        var documents = await _invoices.Find(filter)
            .Sort(DefaultSort)
            .Skip((int)skip)
            .Limit(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Invoice>(MapValid(documents), query.Page, query.PageSize, totalCount);
    }

    public async Task<IReadOnlyList<CustomerSummary>> GetCustomersAsync(CancellationToken cancellationToken)
    {
        BsonDocument[] stages =
        [
            new("$group", new BsonDocument
            {
                { "_id", "$" + InvoiceFields.CustomerId },
                { "customerName", new BsonDocument("$first", "$" + InvoiceFields.CustomerName) },
                { "invoiceCount", new BsonDocument("$sum", 1) },
            }),
            new("$sort", new BsonDocument { { "customerName", 1 }, { "_id", 1 } }),
        ];

        var groups = await (await _invoices.AggregateAsync(
                PipelineDefinition<BsonDocument, BsonDocument>.Create(stages),
                cancellationToken: cancellationToken))
            .ToListAsync(cancellationToken);

        var customers = new List<CustomerSummary>(groups.Count);
        foreach (var group in groups)
        {
            // Sin cliente no hay nada por lo que filtrar en el dashboard.
            var id = group["_id"];
            if (id.IsBsonNull || id is BsonString { Value.Length: 0 })
            {
                continue;
            }

            if (!TryGetText(id, out var customerId))
            {
                logger.LogWarning("Se omitió un cliente porque su customerId tiene un tipo no admitido ({BsonType}).", id.BsonType);
                continue;
            }

            var name = group["customerName"];
            var customerName = !name.IsBsonNull && TryGetText(name, out var text) ? text : string.Empty;

            customers.Add(new CustomerSummary(customerId, customerName, group["invoiceCount"].ToInt32()));
        }

        return customers;
    }

    public async Task<InvoiceStatusCounts> GetStatusCountsAsync(CancellationToken cancellationToken)
    {
        BsonDocument[] stages =
        [
            new("$group", new BsonDocument
            {
                { "_id", "$" + InvoiceFields.Status },
                { "count", new BsonDocument("$sum", 1) },
            }),
        ];

        var groups = await (await _invoices.AggregateAsync(
                PipelineDefinition<BsonDocument, BsonDocument>.Create(stages),
                cancellationToken: cancellationToken))
            .ToListAsync(cancellationToken);

        int total = 0, firstReminder = 0, secondReminder = 0, deactivated = 0;
        foreach (var group in groups)
        {
            var count = group["count"].ToInt32();
            total += count;

            switch (group["_id"] is BsonString status ? status.Value : null)
            {
                case InvoiceStatus.FirstReminderValue:
                    firstReminder += count;
                    break;
                case InvoiceStatus.SecondReminderValue:
                    secondReminder += count;
                    break;
                case InvoiceStatus.DeactivatedValue:
                    deactivated += count;
                    break;
            }
        }

        return new InvoiceStatusCounts(total, firstReminder, secondReminder, deactivated);
    }

    public async Task<bool> TryAcquireLeaseAsync(
        string invoiceId,
        InvoiceStatus expectedStatus,
        string runId,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);

        // El vencimiento se evalúa y se calcula con la hora del servidor de MongoDB ($$NOW), no con la
        // del proceso: así, procesos en máquinas con relojes desfasados no pueden robarse un lease vigente.
        //
        // Libre = sin lease, lease que ya pertenece a esta ejecución o lease vencido. En la comparación
        // de $expr, un expiresAt ausente o de tipo no fecha es menor que cualquier fecha, así que un
        // lease malformado se considera vencido y la factura no queda bloqueada para siempre.
        var leaseIsFree = new BsonDocument("$or", new BsonArray
        {
            new BsonDocument(InvoiceFields.Lease, BsonNull.Value),
            new BsonDocument(InvoiceFields.LeaseRunIdPath, runId),
            new BsonDocument("$expr", new BsonDocument("$lte", new BsonArray
            {
                "$" + InvoiceFields.LeaseExpiresAtPath,
                "$$NOW",
            })),
        });

        var filter = Filter.And(
            IdFilter(invoiceId),
            Filter.Eq(InvoiceFields.Status, expectedStatus.Value),
            new BsonDocumentFilterDefinition<BsonDocument>(leaseIsFree));

        // Actualización con pipeline para poder usar $$NOW. $literal evita que un runId que empiece
        // por "$" se interprete como una ruta de campo.
        var durationMilliseconds = Math.Max(1L, (long)Math.Ceiling(leaseDuration.TotalMilliseconds));
        var update = Update.Pipeline(PipelineDefinition<BsonDocument, BsonDocument>.Create(
            new BsonDocument("$set", new BsonDocument(InvoiceFields.Lease, new BsonDocument
            {
                { InvoiceFields.LeaseRunId, new BsonDocument("$literal", runId) },
                { InvoiceFields.LeaseExpiresAt, new BsonDocument("$add", new BsonArray { "$$NOW", durationMilliseconds }) },
            }))));

        var result = await _invoices.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }

    public async Task<bool> TryTransitionAsync(
        string invoiceId,
        string runId,
        InvoiceStatus expectedStatus,
        InvoiceStatus nextStatus,
        LastReminder reminder,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        ArgumentNullException.ThrowIfNull(reminder);

        var filter = Filter.And(
            IdFilter(invoiceId),
            Filter.Eq(InvoiceFields.Status, expectedStatus.Value),
            Filter.Eq(InvoiceFields.LeaseRunIdPath, runId));

        var update = Update
            .Set(InvoiceFields.Status, nextStatus.Value)
            .Set(InvoiceFields.LastReminder, InvoiceDocumentMapper.ToBsonDocument(reminder))
            .Set(InvoiceFields.UpdatedAt, timeProvider.GetUtcNow().UtcDateTime)
            .Unset(InvoiceFields.Lease);

        var result = await _invoices.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }

    public async Task ReleaseLeaseAsync(string invoiceId, string runId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);

        var filter = Filter.And(IdFilter(invoiceId), Filter.Eq(InvoiceFields.LeaseRunIdPath, runId));
        await _invoices.UpdateOneAsync(filter, Update.Unset(InvoiceFields.Lease), cancellationToken: cancellationToken);
    }

    /// <summary>
    /// El _id se expone como texto. Si tiene forma de ObjectId se busca con ambos tipos, porque
    /// el documento pudo guardarse con un ObjectId generado por MongoDB o con un string.
    /// </summary>
    private static FilterDefinition<BsonDocument> IdFilter(string invoiceId) =>
        ObjectId.TryParse(invoiceId, out var objectId)
            ? Filter.In<BsonValue>(InvoiceFields.Id, [new BsonObjectId(objectId), new BsonString(invoiceId)])
            : Filter.Eq(InvoiceFields.Id, invoiceId);

    /// <summary>Los valores null o vacíos no filtran. El número de factura se busca como texto literal contenido.</summary>
    private static FilterDefinition<BsonDocument> BuildSearchFilter(InvoiceQuery query)
    {
        var filters = new List<FilterDefinition<BsonDocument>>();

        if (!string.IsNullOrEmpty(query.CustomerId))
        {
            filters.Add(Filter.Eq(InvoiceFields.CustomerId, query.CustomerId));
        }

        if (!string.IsNullOrEmpty(query.Status))
        {
            filters.Add(Filter.Eq(InvoiceFields.Status, query.Status));
        }

        if (!string.IsNullOrEmpty(query.InvoiceNumber))
        {
            filters.Add(Filter.Regex(
                InvoiceFields.InvoiceNumber,
                new BsonRegularExpression(Regex.Escape(query.InvoiceNumber), "i")));
        }

        return filters.Count == 0 ? Filter.Empty : Filter.And(filters);
    }

    private static bool TryGetText(BsonValue value, out string text)
    {
        try
        {
            text = InvoiceDocumentMapper.ToText(value, string.Empty);
            return true;
        }
        catch (FormatException)
        {
            text = string.Empty;
            return false;
        }
    }

    private List<Invoice> MapValid(List<BsonDocument> documents)
    {
        var invoices = new List<Invoice>(documents.Count);
        foreach (var document in documents)
        {
            if (InvoiceDocumentMapper.TryToInvoice(document, out var invoice, out var error))
            {
                invoices.Add(invoice);
            }
            else
            {
                var id = document.TryGetValue(InvoiceFields.Id, out var value) ? value.ToString() : "(sin _id)";
                logger.LogWarning("Se omitió la factura {InvoiceId} porque su documento no es válido: {Error}", id, error);
            }
        }

        return invoices;
    }
}
