using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.AppHost.Testing.Tests;

public sealed class PublishedComposeFileTests
{
    private const string Site = "orders";
    private const string Queue = "orders-queue";
    private const string Store = "orders-store";
    private const string Password = "${STORE_PASSWORD}";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachServiceHasItsOwnPartOfTheFile()
    {
        var file = await PublishAsync(AddServices);

        Assert.Equal([Queue, Store], file.Services.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("image: \"nats:2\"", file.Services[Queue], StringComparison.Ordinal);
        Assert.DoesNotContain("postgres", file.Services[Queue], StringComparison.Ordinal);
        Assert.Contains("image: \"postgres:18\"", file.Services[Store], StringComparison.Ordinal);
        Assert.Contains("\nnetworks:", file.Text, StringComparison.Ordinal);
        Assert.All(file.Services.Values, service => Assert.DoesNotContain("driver: \"bridge\"", service, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheServicesThatAreGivenASecretAreNamed()
    {
        var file = await PublishAsync(AddServices);

        Assert.Equal([Store], file.ServicesWith(Password));
        Assert.Equal([Queue, Store], file.ServicesWith("image:"));
        Assert.Empty(file.ServicesWith("${OTHER_PASSWORD}"));
    }

    [Fact]
    public void AScriptInAServiceIsNotTakenForTheNextService()
    {
        var file = new PublishedComposeFile("services:\r\n  a:\r\n    command: |\r\n      b:\r\n        c\r\n  b:\r\n    image: \"x\"\r\n");

        Assert.Equal("    command: |\n      b:\n        c", file.Services["a"]);
        Assert.Equal("    image: \"x\"\n", file.Services["b"]);
    }

    [Fact]
    public async Task AFileThatTheServerWouldRefuseIsRefusedWhenTheSiteIsNamed()
    {
        var refusal = await Assert.ThrowsAsync<DistributedApplicationException>(() => PublishAsync(AddServices, Site));

        Assert.Contains($"'{Queue}' has no memory limit", refusal.Message, StringComparison.Ordinal);
        Assert.Contains($"'{Store}' has no memory limit", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileThatTheServerCanRunIsReadWhenTheSiteIsNamed()
    {
        var file = await PublishAsync(builder => builder.AddContainer(Queue, "nats", "2").WithComposeMemoryLimit(256), Site);

        Assert.Equal([Queue], file.Services.Keys);
    }

    // Otherwise a test that misspells the site would pass without a check.
    [Fact]
    public async Task ASiteThatTheAppHostDoesNotHaveIsRefused() =>
        await Assert.ThrowsAsync<DistributedApplicationException>(() => PublishAsync(AddServices, "invoices"));

    // Aspire wrote the passwords that it generated for a test beside those of real deployments, in the home folder.
    [Fact]
    public async Task NothingIsKeptBesideTheStateOfRealDeployments()
    {
        IDeploymentStateManager? state = null;
        await PublishAsync(builder =>
        {
            AddServices(builder);
            builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
            {
                state = started.Services.GetRequiredService<IDeploymentStateManager>();
                return Task.CompletedTask;
            });
        });

        Assert.NotNull(state);
        Assert.Null(state.StateFilePath);
        var section = await state.AcquireSectionAsync("Parameters", Token);
        section.Data["orders-postgres-password"] = "secret";
        await state.SaveSectionAsync(section, Token);
        Assert.Empty((await state.AcquireSectionAsync("Parameters", Token)).Data);
    }

    [Fact]
    public async Task ALibraryGivenAsTheAppHostIsRefused()
    {
        var refusal = await Assert.ThrowsAsync<ArgumentException>(
            () => PublishedComposeFile.PublishAsync(typeof(PublishedComposeFile).Assembly, cancellationToken: Token));

        Assert.Contains("Pass the app host's assembly", refusal.Message, StringComparison.Ordinal);
    }

    private static void AddServices(IDistributedApplicationBuilder builder)
    {
        builder.AddContainer(Queue, "nats", "2");
        builder.AddContainer(Store, "postgres", "18").WithEnvironment("POSTGRES_PASSWORD", builder.AddParameter("store-password", secret: true));
    }

    private static Task<PublishedComposeFile> PublishAsync(Action<IDistributedApplicationBuilder> model, string? site = null) =>
        PublishedComposeFile.PublishAsync(
            arguments =>
            {
                var builder = Model.CreateBuilder(arguments);
                builder.AddDockerComposeEnvironment("orders-compose").WithDashboard(false).WithPackStep(Site);
                model(builder);
                return Task.FromResult(builder);
            },
            site,
            Token);
}
