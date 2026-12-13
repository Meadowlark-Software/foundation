namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class ApiDocumentBuildTests
{
    private const string DocumentTool = "GetDocument.Insider";
    private const string Api = "Shop.Web.Api.Host";

    [Theory]
    [InlineData(DocumentTool, true)]
    [InlineData(Api, false)]
    [InlineData("getdocument.insider", false)]
    [InlineData(null, false)]
    public void OnlyTheDocumentToolAsEntryAssemblyIsTheDocumentBuild(string? entryAssemblyName, bool expected) =>
        Assert.Equal(expected, ApiDocumentBuild.IsTool(entryAssemblyName));

    [Fact]
    public void TheTestsAreNotTheDocumentBuild() => Assert.False(ApiDocumentBuild.IsRunning);
}
