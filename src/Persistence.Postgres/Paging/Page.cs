namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Represents one page of rows and the cursor to the next page.</summary>
/// <typeparam name="T">The type of the rows.</typeparam>
/// <param name="Items">The page's rows, in order.</param>
/// <param name="Next">
/// The cursor to pass as <see cref="PageRequest.After"/> for the next page, or <see langword="null"/> if this is the last page.
/// </param>
public sealed record Page<T>(IReadOnlyList<T> Items, string? Next)
{
    /// <summary>Projects each row of the page into a new form, such as the API's own.</summary>
    /// <typeparam name="TResult">The type of the projected rows.</typeparam>
    /// <param name="selector">A transform function to apply to each row.</param>
    /// <returns>A page with the projected rows and the same <see cref="Next"/> cursor.</returns>
    public Page<TResult> Select<TResult>(Func<T, TResult> selector) => new([.. Items.Select(selector)], Next);
}
