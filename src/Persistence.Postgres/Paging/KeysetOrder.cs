using System.Linq.Expressions;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Represents the order to page through rows in: a sort key, then a unique key that breaks ties.</summary>
/// <typeparam name="T">The type of the rows.</typeparam>
/// <typeparam name="TSort">The type of the sort key.</typeparam>
/// <typeparam name="TKey">The type of the unique key.</typeparam>
/// <param name="SortKey">The key rows are sorted by, such as <c>order =&gt; order.PlacedAt</c>.</param>
/// <param name="UniqueKey">A key no two rows share, such as <c>order =&gt; order.Id</c>.</param>
/// <param name="Descending">A value indicating whether the largest keys come first.</param>
/// <remarks>
/// Neither key may be null. Both keys sort the same way. An index on the two keys, in that order, lets each page be read
/// from the index.
/// </remarks>
public sealed record KeysetOrder<T, TSort, TKey>(
    Expression<Func<T, TSort>> SortKey,
    Expression<Func<T, TKey>> UniqueKey,
    bool Descending = false)
{
    /// <summary>Gets the order's name, stored in each cursor so a cursor from another order is rejected.</summary>
    internal string Name => $"{SortKey.Body} {UniqueKey.Body} {(Descending ? "desc" : "asc")}";
}
