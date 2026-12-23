using System.Security.Claims;
using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web.SignIn.Native;

internal sealed class HouseholdDetails : ISessionDetails
{
    public ValueTask<object?> DetailsOfAsync(ClaimsPrincipal person, CancellationToken cancellationToken) =>
        ValueTask.FromResult<object?>(new Household("home"));
}
