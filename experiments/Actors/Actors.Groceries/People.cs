using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Knows who may use the app, by the setting <c>People</c>: email addresses, or a provider's own IDs, separated by semicolons.</summary>
/// <remarks>It is asked as someone signs in, and again on each request, so that one taken off the list is out once the app restarts.</remarks>
internal sealed class People : IPersonCheck
{
    public const string Setting = "People";

    private readonly HashSet<string> _keys;
    private readonly HashSet<string> _emails;
    private readonly bool _isDevelopment;

    public People(IConfiguration configuration, IHostEnvironment environment)
    {
        var allowed = (configuration[Setting] ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _keys = allowed.Where(each => !each.Contains('@', StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        _emails = allowed.Where(each => each.Contains('@', StringComparison.Ordinal)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _isDevelopment = environment.IsDevelopment();
        if (allowed.Length == 0 && !_isDevelopment)
        {
            throw new InvalidOperationException(
                $"The setting '{Setting}' names nobody, so nobody could use the app. Give the email addresses of those who may, separated by ';'.");
        }
    }

    /// <summary>Tells whether a person may use the app.</summary>
    /// <param name="person">The person, with an email address only if the provider says that it is theirs.</param>
    public bool May(ClaimsPrincipal person) =>
        person.PersonKey() is { } key
        && (_keys.Contains(key)
            || (person.FindFirst(ClaimTypes.Email)?.Value is { } email && _emails.Contains(email))

            // Signed in by name, which works only in development, and only from the same computer.
            || (_isDevelopment && key.StartsWith("development:", StringComparison.Ordinal)));

    public ValueTask<bool> MayKeepSessionAsync(ClaimsPrincipal person, CancellationToken cancellationToken) => ValueTask.FromResult(May(person));
}
