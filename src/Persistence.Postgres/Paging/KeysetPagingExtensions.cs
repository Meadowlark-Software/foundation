using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Meadowlark.Foundation.Platform;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

// Static because extension methods must be.

/// <summary>Provides extension methods that read a query one page at a time, by keyset rather than offset.</summary>
public static class KeysetPagingExtensions
{
    private static readonly Expression Functions = Expression.Property(null, typeof(EF), nameof(EF.Functions));

    /// <summary>Reads the page of <paramref name="query"/> that <paramref name="request"/> asks for.</summary>
    /// <typeparam name="T">The type of the rows.</typeparam>
    /// <typeparam name="TSort">The type of the sort key.</typeparam>
    /// <typeparam name="TKey">The type of the unique key.</typeparam>
    /// <param name="query">The query to page through.</param>
    /// <param name="order">The order to page in.</param>
    /// <param name="request">The page to read.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is the page, or <see langword="null"/> if the request's cursor is not valid for
    /// <paramref name="order"/>. <c>OkOrBadCursor</c> in <c>Meadowlark.Foundation.Web</c> responds to <see langword="null"/>
    /// with a bad request.
    /// </returns>
    /// <remarks>
    /// Each page costs the same however deep it is, and rows added or removed between pages do not make later rows repeat
    /// or be skipped.
    /// </remarks>
    public static async Task<Page<T>?> ToPageAsync<T, TSort, TKey>(
        this IQueryable<T> query,
        KeysetOrder<T, TSort, TKey> order,
        PageRequest request,
        CancellationToken cancellationToken)
    {
        if (request.After is not null)
        {
            var after = KeysetCursor<TSort, TKey>.Read(request.After, order.Name);
            if (after is null)
            {
                return null;
            }

            query = query.Where(Beyond(order, after));
        }

        var ordered = order.Descending
            ? query.OrderByDescending(order.SortKey).ThenByDescending(order.UniqueKey)
            : query.OrderBy(order.SortKey).ThenBy(order.UniqueKey);

        // One more than the page holds, to learn whether another page follows without counting.
        List<T> rows;
        try
        {
            rows = await ordered.Take(request.Rows + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidCastException exception) when (request.After is not null && exception.InnerException is ArgumentException)
        {
            // Npgsql rejects a DateTime whose Kind does not match its column, such as one without a zone from a cursor
            // changed by hand. Only the column determines the Kind, so the cursor cannot be checked earlier.
            return null;
        }

        if (rows.Count <= request.Rows)
        {
            return new Page<T>(rows, null);
        }

        rows.RemoveAt(rows.Count - 1);
        var last = rows[^1];
        var next = new KeysetCursor<TSort, TKey>(order.Name, order.SortKey.Compile()(last), order.UniqueKey.Compile()(last));
        return new Page<T>(rows, next.Write());
    }

    /// <summary>
    /// Builds the Postgres row comparison <c>(sort, key) &gt; (@sort, @key)</c>, or <c>&lt;</c> when descending, which an
    /// index on the two keys answers directly.
    /// </summary>
    /// <remarks>The cursor's values are read from an object, so EF passes them as parameters.</remarks>
    private static Expression<Func<T, bool>> Beyond<T, TSort, TKey>(KeysetOrder<T, TSort, TKey> order, KeysetCursor<TSort, TKey> after)
    {
        var row = Expression.Parameter(typeof(T), "row");
        var rowKeys = Tuple(
            new ParameterReplacer(order.SortKey.Parameters[0], row).Visit(order.SortKey.Body),
            new ParameterReplacer(order.UniqueKey.Parameters[0], row).Visit(order.UniqueKey.Body));
        var holder = Expression.Constant(after);
        var cursorKeys = Tuple(
            Expression.Property(holder, nameof(KeysetCursor<TSort, TKey>.Sort)),
            Expression.Property(holder, nameof(KeysetCursor<TSort, TKey>.Key)));

        var comparison = order.Descending ? nameof(NpgsqlDbFunctionsExtensions.LessThan) : nameof(NpgsqlDbFunctionsExtensions.GreaterThan);
        var method = typeof(NpgsqlDbFunctionsExtensions).GetMethod(comparison, [typeof(DbFunctions), typeof(ITuple), typeof(ITuple)])
            ?? throw new InvalidOperationException($"Npgsql has no {comparison} for row values.");
        return Expression.Lambda<Func<T, bool>>(Expression.Call(method, Functions, rowKeys, cursorKeys), row);
    }

    private static UnaryExpression Tuple(Expression first, Expression second)
    {
        var type = typeof(ValueTuple<,>).MakeGenericType(first.Type, second.Type);
        var constructor = type.GetConstructor([first.Type, second.Type])
            ?? throw new InvalidOperationException($"{type} has no constructor of its two items.");
        return Expression.Convert(Expression.New(constructor, first, second), typeof(ITuple));
    }

    /// <summary>Provides a visitor that replaces one lambda parameter with another, so two key selectors read the same row.</summary>
    private sealed class ParameterReplacer : ExpressionVisitor
    {
        private readonly ParameterExpression _from;
        private readonly ParameterExpression _to;

        public ParameterReplacer(ParameterExpression from, ParameterExpression to)
        {
            _from = from;
            _to = to;
        }

        protected override Expression VisitParameter(ParameterExpression node) => node == _from ? _to : node;
    }
}
