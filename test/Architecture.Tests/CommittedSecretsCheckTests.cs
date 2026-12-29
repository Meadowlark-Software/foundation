namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class CommittedSecretsCheckTests
{
    private const string File = "src/appsettings.json";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Each sample is split, so this file does not hold what the check looks for.
    [Theory]
    [InlineData("-----BEGIN " + "PRIVATE KEY-----", "a private key")]
    [InlineData("-----BEGIN OPENSSH " + "PRIVATE KEY-----", "a private key")]
    [InlineData("ANTHROPIC_API_KEY=sk-" + "ant-api03-abcdefghijklmnopqrstuvwxyz", "an Anthropic API key")]
    [InlineData("sk-" + "proj-abcdefghijklmnopqrstuvwxyz", "an OpenAI API key")]
    [InlineData("ghp" + "_abcdefghijklmnopqrstuvwxyz0123456789", "a GitHub token")]
    [InlineData("github" + "_pat_abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG", "a GitHub token")]
    [InlineData("//registry.npmjs.org/:_authToken=npm" + "_abcdefghijklmnopqrstuvwxyz0123456789", "an npm token")]
    [InlineData("oy" + "2abcdefghijklmnopqrstuvwxyz0123456789abcdefg", "a NuGet API key")]
    [InlineData("AK" + "IAABCDEFGHIJKLMNOP", "an AWS access key")]
    [InlineData("AI" + "zaabcdefghijklmnopqrstuvwxyz012345678", "a Google API key")]
    [InlineData("xo" + "xb-1234567890-abcdef", "a Slack token")]
    [InlineData("sk" + "_live_abcdefghijklmnopqrstuvwxyz", "a Stripe live key")]
    [InlineData("AccountName=files;Account" + "Key=abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz==", "an Azure storage or Service Bus key")]
    [InlineData("Host=orders.postgres.database.azure.com;Username=app;Pass" + "word=Tr0ub4dor&3", "a database password")]
    [InlineData("Server=tcp:10.1.2.3,1433;Database=orders;P" + "wd=Tr0ub4dor&3", "a database password")]
    [InlineData("postgres://app:" + "Tr0ub4dor3@db.wren.dev:5432/orders", "a database password")]
    public async Task ASecretIsNamedByItsKindAndLineAndNotShown(string secret, string kind)
    {
        var repository = await new InMemoryRepository().WithFileAsync(File, $"first\n{secret}\n");

        var violation = Assert.Single((await RunAsync(repository, [File])).Violations);

        Assert.Equal($"{File}:2", violation.Location);
        Assert.Contains($"holds {kind};", violation.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, violation.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Host=localhost;Port=5432;Username=postgres;Password=postgres")]
    [InlineData("Host=127.0.0.1;Username=postgres;Password=postgres")]
    [InlineData("Host=orders-db;Username=postgres;Password=postgres")]
    [InlineData("Host=db.example.com;Username=app;Password=anything-at-all")]
    [InlineData("Host=orders.postgres.database.azure.com;Username=app;Password=<password>")]
    [InlineData("Host={postgres.host};Password={postgres.password}")]
    [InlineData("postgres://app:${PASSWORD}@db.wren.dev/orders")]
    [InlineData("https://github.com/Meadowlark-Software/foundation")]
    [InlineData("dotnet user-secrets set \"Parameters:anthropic-api-key\" \"<key>\"")]
    public async Task APlaceholderOrALocalPasswordPasses(string text)
    {
        var repository = await new InMemoryRepository().WithFileAsync(File, text);

        Assert.True((await RunAsync(repository, [File])).Passed);
    }

    [Fact]
    public async Task AnExceptionAllowsItsFileAndIsReportedOnceTheFileHoldsNoSecret()
    {
        var repository = await new InMemoryRepository().WithFileAsync(File, "-----BEGIN " + "PRIVATE KEY-----");

        Assert.True((await RunAsync(repository, [File], File)).Passed);

        await repository.WithFileAsync(File, "{}");

        Assert.Contains("remove it from the list", Assert.Single((await RunAsync(repository, [File], File)).Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABinaryFileAndOneDeletedButNotCommittedAreSkipped()
    {
        var repository = await new InMemoryRepository().WithFileAsync("logo.png", "\0-----BEGIN " + "PRIVATE KEY-----");
        await repository.WithFileAsync(File, "{}");

        var result = await RunAsync(repository, ["logo.png", "deleted.txt", File]);

        Assert.True(result.Passed);
        Assert.Equal([File], result.Inspected);
    }

    private static Task<CheckResult> RunAsync(InMemoryRepository repository, IReadOnlyList<string> committable, params string[] exceptions) =>
        new CommittedSecretsCheck(repository.Root, exceptions, repository.FileSystem, new GivenFiles(committable)).RunAsync(Token);

    private sealed class GivenFiles : ICommittableFiles
    {
        private readonly IReadOnlyList<string> _files;

        public GivenFiles(IReadOnlyList<string> files)
        {
            _files = files;
        }

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken) => Task.FromResult(_files);
    }
}
