using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace InvoiceReminder.Infrastructure.Persistence.Users;

/// <summary>
/// Usuarios en MongoDB. El nombre se guarda normalizado (minúsculas) en un campo con índice
/// único, así que dos usuarios no pueden diferir solo en mayúsculas.
/// </summary>
internal sealed class MongoUserRepository(IMongoDatabase database) : IUserRepository
{
    private readonly IMongoCollection<UserDocument> _users =
        database.GetCollection<UserDocument>(MongoCollectionNames.Users);

    public async Task<AppUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(username);
        var normalized = Normalize(username);
        var document = await _users.Find(user => user.NormalizedUsername == normalized)
            .FirstOrDefaultAsync(cancellationToken);
        return document?.ToModel();
    }

    public async Task<bool> TryCreateAsync(AppUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        try
        {
            await _users.InsertOneAsync(UserDocument.FromModel(user), cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public Task<long> CountAsync(CancellationToken cancellationToken) =>
        _users.CountDocumentsAsync(FilterDefinition<UserDocument>.Empty, cancellationToken: cancellationToken);

    internal static string Normalize(string username) => username.Trim().ToLowerInvariant();
}

[BsonIgnoreExtraElements]
internal sealed class UserDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("username")]
    public string Username { get; set; } = string.Empty;

    [BsonElement("normalizedUsername")]
    public string NormalizedUsername { get; set; } = string.Empty;

    [BsonElement("passwordHash")]
    public string PasswordHash { get; set; } = string.Empty;

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    public static UserDocument FromModel(AppUser user) => new()
    {
        Id = user.Id,
        Username = user.Username.Trim(),
        NormalizedUsername = MongoUserRepository.Normalize(user.Username),
        PasswordHash = user.PasswordHash,
        CreatedAt = MongoDateTime.ToUtc(user.CreatedAt),
    };

    public AppUser ToModel() => new(Id, Username, PasswordHash, CreatedAt);
}
