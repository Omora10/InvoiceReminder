namespace InvoiceReminder.Infrastructure.Persistence;

/// <summary>Nombres de las colecciones de MongoDB.</summary>
internal static class MongoCollectionNames
{
    public const string Invoices = "invoices";
    public const string ProcessingRuns = "processing_runs";
    public const string ReminderHistory = "reminder_history";
    public const string Users = "users";
}
