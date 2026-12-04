namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Which page to load: the one after the cursor a page gave as <see cref="Page{T}.Next"/>, or the first.</summary>
/// <param name="After">The previous page's <see cref="Page{T}.Next"/>, or null for the first page.</param>
/// <param name="Size">How many rows a page holds, from 1 to <see cref="MaxSize"/>; a size outside that is brought within it.</param>
public sealed record PageRequest(string? After = null, int Size = PageRequest.DefaultSize)
{
    /// <summary>The rows a page holds when the request does not say.</summary>
    public const int DefaultSize = 50;

    /// <summary>The most rows a page holds, so a request cannot ask the database for everything at once.</summary>
    public const int MaxSize = 200;

    /// <summary>The size asked for, brought within 1 to <see cref="MaxSize"/>.</summary>
    public int Rows => Math.Clamp(Size, 1, MaxSize);
}
