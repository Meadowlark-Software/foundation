namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>One page of rows, and the cursor to the page after it, or null when this is the last.</summary>
/// <param name="Items">The page's rows, in order.</param>
/// <param name="Next">The cursor to pass as <see cref="PageRequest.After"/> for the next page; null after the last.</param>
public sealed record Page<T>(IReadOnlyList<T> Items, string? Next)
{
    /// <summary>The same page with each row turned into another shape, such as the API's own.</summary>
    public Page<TResult> Select<TResult>(Func<T, TResult> selector) => new([.. Items.Select(selector)], Next);
}
