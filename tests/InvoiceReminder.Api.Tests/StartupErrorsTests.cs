using System.Net;
using InvoiceReminder.Api.Configuration;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace InvoiceReminder.Api.Tests;

public sealed class StartupErrorsTests
{
    private static readonly ConnectionId Connection =
        new(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));

    [Fact]
    public void Authentication_failure_explains_the_volume_password()
    {
        var help = StartupErrors.Describe(new MongoAuthenticationException(Connection, "Authentication failed."));

        Assert.NotNull(help);
        Assert.Contains("MONGO_ROOT_PASSWORD", help);
        Assert.Contains("docker compose down -v", help);
    }

    [Fact]
    public void Timeout_explains_how_to_start_mongodb()
    {
        var help = StartupErrors.Describe(new TimeoutException("A timeout occurred after 10000ms selecting a server."));

        Assert.NotNull(help);
        Assert.Contains("Docker Desktop", help);
    }

    [Fact]
    public void Finds_known_error_inside_inner_exceptions()
    {
        var wrapped = new InvalidOperationException("outer", new MongoAuthenticationException(Connection, "Authentication failed."));

        Assert.NotNull(StartupErrors.Describe(wrapped));
    }

    [Fact]
    public void Unknown_errors_are_not_described()
    {
        Assert.Null(StartupErrors.Describe(new InvalidOperationException("otro error")));
    }
}
