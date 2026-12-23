using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web.SignIn.Native;

internal sealed class EveryoneIsAdmin : IPersonRoles
{
    public ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IReadOnlyCollection<string>>(["admin"]);
}
