using System.Linq.Expressions;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>
/// An order to page through rows by: a key to sort by, such as when an order was placed, then a unique key, such as its
/// ID, to break ties, both the same way. Neither key may be null. An index on the two, in that order, lets each page be
/// read straight from it.
/// </summary>
/// <param name="SortKey">What rows are sorted by, such as <c>order =&gt; order.PlacedAt</c>.</param>
/// <param name="UniqueKey">A key no two rows share, such as <c>order =&gt; order.Id</c>, that breaks ties.</param>
/// <param name="Descending">Whether the largest come first.</param>
public sealed record KeysetOrder<T, TSort, TKey>(
    Expression<Func<T, TSort>> SortKey,
    Expression<Func<T, TKey>> UniqueKey,
    bool Descending = false)
{
    /// <summary>The order's name, kept in each cursor so one from another order is not read as this one's.</summary>
    internal string Name => $"{SortKey.Body} {UniqueKey.Body} {(Descending ? "desc" : "asc")}";
}
