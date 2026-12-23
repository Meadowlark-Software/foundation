using Meadowlark.Foundation.Jobs;

namespace Meadowlark.Foundation.Web.SignIn.Native;

internal sealed class TidyJob : IScheduledJob
{
    public Task<JobPass> RunPassAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("The job fails.");
}
