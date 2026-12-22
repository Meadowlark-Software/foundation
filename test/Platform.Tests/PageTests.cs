namespace Meadowlark.Foundation.Platform.Tests;

public sealed class PageTests
{
    [Fact]
    public void EachRowIsProjectedAndTheCursorKept()
    {
        var page = new Page<int>([1, 2], "next").Select(number => $"number {number}");

        Assert.Equal(["number 1", "number 2"], page.Items);
        Assert.Equal("next", page.Next);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(20, 20)]
    [InlineData(PageRequest.MaxSize + 1, PageRequest.MaxSize)]
    public void ASizeOutsideTheRangeIsClampedToIt(int size, int rows) => Assert.Equal(rows, new PageRequest(Size: size).Rows);

    [Fact]
    public void ARequestForNothingInParticularIsForTheFirstPageAtTheDefaultSize()
    {
        var request = new PageRequest();

        Assert.Null(request.After);
        Assert.Equal(PageRequest.DefaultSize, request.Rows);
    }
}
