namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// The roles a signed-in person has, as the service decides them, such as from its own table of administrators.
/// <c>AddPersonRoles</c> registers it, and each request's person gets them as <c>Role</c> claims, so
/// <c>RequireRole</c> and <c>User.IsInRole</c> read them and the session answers them to the client.
/// </summary>
/// <remarks>
/// It is asked on every request that carries a session, from that request's scope, so a change to a person's roles
/// counts from their next request; cache in it if asking costs more than a read of one row.
/// </remarks>
public interface IPersonRoles
{
    /// <summary>The roles of the person known by <paramref name="person"/>, their <c>PersonKey()</c>; none for a person with none.</summary>
    ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken);
}
