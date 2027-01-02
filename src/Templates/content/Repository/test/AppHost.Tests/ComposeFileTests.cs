using System.Reflection;
using Meadowlark.Foundation.AppHost.Testing;

namespace Meadowlark.Starling.AppHost.Tests;

/// <summary>Reads the Docker Compose file that the app host publishes for the server. Nothing is built, started, or deployed.</summary>
public sealed class ComposeFileTests
{
    private const string Api = "starling-api";
    private const string Migrations = "starling-migrations";
    private const string Postgres = "starling-postgres";

    // Naming the site makes the checks that a deploy makes: that the services' names start with the site's, that each has a
    // memory limit, and that none takes a port of the server.
    [Fact]
    public async Task TheServerCanRunWhatADeploySends()
    {
        var file = await PublishAsync();

        Assert.Equal([Api, Migrations, Postgres], file.Services.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([Api], file.ServicesWith("- \"caddy_sites\""));
    }

    // The API, which anyone can reach, never gets the administrator's login.
    [Theory]
    [InlineData("${STARLING_POSTGRES_PASSWORD}", Migrations, Postgres)]
    [InlineData("${DATA_PROTECTION_CERTIFICATE_PASSWORD}", Api, Migrations)]
    [InlineData("${SIGN_IN_CLIENT_SECRET}", Api)]
    public async Task ASecretIsGivenOnlyToTheServicesThatNeedIt(string secret, params string[] expected)
    {
        var file = await PublishAsync();

        Assert.Equal(expected, file.ServicesWith(secret));
    }

    // The assembly is loaded by name because every host's class is called Program.
    private static Task<PublishedComposeFile> PublishAsync() => PublishedComposeFile.PublishAsync(
        Assembly.Load("Meadowlark.Starling.AppHost"), site: "starling", cancellationToken: TestContext.Current.CancellationToken);
}
