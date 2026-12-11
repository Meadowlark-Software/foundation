using Meadowlark.Foundation.AppHost.Testing;

namespace Meadowlark.Foundation.AppHost.Testing.Tests;

public sealed class HostArgumentsTests
{
    private const string ContentRoot = "/app";

    [Fact]
    public void EachVariableIsAKeyWithItsSectionsSeparatedByColons()
    {
        var arguments = HostArguments.From(new Dictionary<string, string> { ["ConnectionStrings__orders-db"] = "Host=db;Port=5432" }, null, webHost: true);

        Assert.Contains("--ConnectionStrings:orders-db=Host=db;Port=5432", arguments);
    }

    [Theory]
    [InlineData("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "--FORWARDEDHEADERS_ENABLED=true")]
    [InlineData("DOTNET_RUNNING_IN_CONTAINER", "--RUNNING_IN_CONTAINER=true")]
    public void AVariableWithAHostsPrefixIsAlsoGivenWithoutIt(string variable, string unprefixed)
    {
        var arguments = HostArguments.From(new Dictionary<string, string> { [variable] = "true" }, null, webHost: true);

        Assert.Contains($"--{variable}=true", arguments);
        Assert.Contains(unprefixed, arguments);
    }

    [Fact]
    public void AGenericHostIsNotGivenAspNetsVariablesWithoutTheirPrefix()
    {
        var arguments = HostArguments.From(new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Staging" }, null, webHost: false);

        Assert.Contains("--ASPNETCORE_ENVIRONMENT=Staging", arguments);
        Assert.DoesNotContain("--ENVIRONMENT=Staging", arguments);
        Assert.Contains("--environment=Production", arguments);
    }

    [Fact]
    public void TheHostIsInProductionUnlessAVariableNamesAnEnvironment()
    {
        Assert.Contains("--environment=Production", HostArguments.From(new Dictionary<string, string>(), null, webHost: true));

        var staging = HostArguments.From(new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Staging" }, null, webHost: true);
        Assert.Contains("--ENVIRONMENT=Staging", staging);
        Assert.DoesNotContain("--environment=Production", staging);
    }

    [Fact]
    public void TheContentRootIsGivenWhenKnown()
    {
        Assert.Contains($"--contentRoot={ContentRoot}", HostArguments.From(new Dictionary<string, string>(), ContentRoot, webHost: true));
        Assert.DoesNotContain(HostArguments.From(new Dictionary<string, string>(), null, webHost: true), argument => argument.StartsWith("--contentRoot", StringComparison.Ordinal));
    }
}
