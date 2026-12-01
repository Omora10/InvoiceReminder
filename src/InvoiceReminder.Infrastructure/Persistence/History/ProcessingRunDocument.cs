using InvoiceReminder.Domain;
using MongoDB.Bson.Serialization.Attributes;

namespace InvoiceReminder.Infrastructure.Persistence.History;

/// <summary>
/// Documento de la colección de ejecuciones. Ignora campos desconocidos para que un campo extra
/// (agregado a mano o por una versión futura) no impida leer el historial.
/// </summary>
[BsonIgnoreExtraElements]
internal sealed class ProcessingRunDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("startedAt")]
    public DateTime StartedAt { get; set; }

    [BsonElement("finishedAt")]
    public DateTime? FinishedAt { get; set; }

    [BsonElement("summary")]
    public ProcessingSummaryDocument Summary { get; set; } = new();

    public static ProcessingRunDocument FromDomain(ProcessingRun run) => new()
    {
        Id = run.Id,
        StartedAt = MongoDateTime.ToUtc(run.StartedAt),
        FinishedAt = run.FinishedAt is { } finishedAt ? MongoDateTime.ToUtc(finishedAt) : null,
        Summary = ProcessingSummaryDocument.FromDomain(run.Summary),
    };

    public ProcessingRun ToDomain() => new()
    {
        Id = Id,
        StartedAt = StartedAt,
        FinishedAt = FinishedAt,
        Summary = Summary.ToDomain(),
    };
}

/// <summary>Subdocumento con los totales de una ejecución.</summary>
[BsonIgnoreExtraElements]
internal sealed class ProcessingSummaryDocument
{
    [BsonElement("evaluated")]
    public int Evaluated { get; set; }

    [BsonElement("sent")]
    public int Sent { get; set; }

    [BsonElement("emailFailed")]
    public int EmailFailed { get; set; }

    [BsonElement("conflicts")]
    public int Conflicts { get; set; }

    [BsonElement("sentButNotUpdated")]
    public int SentButNotUpdated { get; set; }

    [BsonElement("errors")]
    public int Errors { get; set; }

    public static ProcessingSummaryDocument FromDomain(ProcessingSummary summary) => new()
    {
        Evaluated = summary.Evaluated,
        Sent = summary.Sent,
        EmailFailed = summary.EmailFailed,
        Conflicts = summary.Conflicts,
        SentButNotUpdated = summary.SentButNotUpdated,
        Errors = summary.Errors,
    };

    public ProcessingSummary ToDomain() =>
        new(Evaluated, Sent, EmailFailed, Conflicts, SentButNotUpdated, Errors);
}
