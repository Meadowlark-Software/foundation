using Meadowlark.Foundation.Persistence.Postgres.Paging;
using Meadowlark.Foundation.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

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
    public void NoPageIsAnsweredAsTheWebPackagesProblemsAre()
    {
        Page<int>? none = null;

        var refused = Assert.IsType<ProblemHttpResult>(none.OkOrBadCursor().Result);

        var expected = Problems.Failed(400, "badCursor");
        Assert.Equal(expected.StatusCode, refused.StatusCode);
        Assert.Equal(expected.ProblemDetails.Extensions, refused.ProblemDetails.Extensions);
    }
}
