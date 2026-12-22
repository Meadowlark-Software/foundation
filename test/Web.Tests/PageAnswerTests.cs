using Meadowlark.Foundation.Platform;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class PageAnswerTests
{
    [Fact]
    public void APageIsAnsweredInTheApisOwnShape()
    {
        var answer = new Page<int>([1, 2], "next").OkOrBadCursor(number => $"number {number}");

        var page = Assert.IsType<Ok<Page<string>>>(answer.Result).Value;
        Assert.Equal(["number 1", "number 2"], page?.Items);
        Assert.Equal("next", page?.Next);
    }

    [Fact]
    public void APageIsAnsweredAsItIsWithNoShapeGiven()
    {
        var answer = new Page<int>([1, 2], null).OkOrBadCursor();

        Assert.Equal([1, 2], Assert.IsType<Ok<Page<int>>>(answer.Result).Value?.Items);
    }

    [Fact]
    public void NoPageIsAnsweredAsABadCursor()
    {
        Page<int>? none = null;

        var refused = Assert.IsType<ProblemHttpResult>(none.OkOrBadCursor().Result);

        Assert.Equal(400, refused.StatusCode);
        Assert.Equal("badCursor", refused.ProblemDetails.Extensions["code"]);
    }
}
