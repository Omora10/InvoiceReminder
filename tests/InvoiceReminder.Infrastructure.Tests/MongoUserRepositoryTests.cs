using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Infrastructure.Tests.Support;

namespace InvoiceReminder.Infrastructure.Tests;

/// <summary>Usuarios contra un MongoDB real.</summary>
public sealed class MongoUserRepositoryTests : IAsyncLifetime
{
    private MongoTestDatabase _db = null!;

    public async Task InitializeAsync()
    {
        _db = new MongoTestDatabase();
        await _db.IndexInitializer.EnsureIndexesAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private IUserRepository Users => _db.UserRepository;

    [MongoFact]
    public async Task Creates_and_finds_user_ignoring_case()
    {
        Assert.True(await Users.TryCreateAsync(new AppUser("u1", "Admin", "hash", DateTime.UtcNow), CancellationToken.None));

        var found = await Users.FindByUsernameAsync("  ADMIN ", CancellationToken.None);

        Assert.NotNull(found);
        Assert.Equal("Admin", found.Username);
        Assert.Equal("hash", found.PasswordHash);
        Assert.Equal(1, await Users.CountAsync(CancellationToken.None));
    }

    [MongoFact]
    public async Task Rejects_duplicate_username_with_different_case()
    {
        await Users.TryCreateAsync(new AppUser("u1", "admin", "hash", DateTime.UtcNow), CancellationToken.None);

        Assert.False(await Users.TryCreateAsync(new AppUser("u2", "ADMIN", "hash", DateTime.UtcNow), CancellationToken.None));
    }

    [MongoFact]
    public async Task Returns_null_for_missing_user()
    {
        Assert.Null(await Users.FindByUsernameAsync("nadie", CancellationToken.None));
    }
}
