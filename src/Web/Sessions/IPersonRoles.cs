namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Defines a service's source of the roles a signed-in person has, such as its own table of administrators.</summary>
/// <remarks>
/// <c>AddPersonRoles</c> registers it. The roles become <c>Role</c> claims, so <c>RequireRole</c> and <c>User.IsInRole</c>
/// read them and the session returns them to the client. It is called from the request's scope on every request that
/// carries a session and is routed to an endpoint that does not allow anonymous requests, so a change takes effect on the
/// next request. If a call costs more than a one-row read, pass a <see cref="PersonRolesCaching"/> to
/// <c>AddPersonRoles</c>.
/// </remarks>
public interface IPersonRoles
{
    /// <summary>Gets the roles of a person.</summary>
    /// <param name="person">The person's key, from <c>PersonKey()</c>.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the person's roles, or an empty collection if they have none.</returns>
    /// <exception cref="PersonRolesUnavailableException">The roles cannot be found now.</exception>
    ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken);
}
