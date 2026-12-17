namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Represents a request for one page of rows.</summary>
/// <param name="After">The previous page's <see cref="Page{T}.Next"/>, or <see langword="null"/> for the first page.</param>
/// <param name="Size">The number of rows per page, from 1 to <see cref="MaxSize"/>; a size outside that range is clamped to it.</param>
public sealed record PageRequest(string? After = null, int Size = PageRequest.DefaultSize)
{
    /// <summary>The default number of rows per page.</summary>
    public const int DefaultSize = 50;

    /// <summary>The maximum number of rows per page.</summary>
    public const int MaxSize = 200;

    /// <summary>Gets <see cref="Size"/> clamped to the range 1 to <see cref="MaxSize"/>.</summary>
    public int Rows => Math.Clamp(Size, 1, MaxSize);
}
