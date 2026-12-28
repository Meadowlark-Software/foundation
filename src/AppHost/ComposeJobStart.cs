namespace Meadowlark.Foundation.AppHost;

/// <summary>Specifies what starts a job that is published to Docker Compose.</summary>
public enum ComposeJobStart
{
    /// <summary>
    /// Each <c>docker compose up</c> runs the job once, after what it waits for, such as the migration job.
    /// </summary>
    OnDeploy,

    /// <summary>
    /// Only <c>docker compose run</c> starts the job, by hand or from a schedule that the server keeps, such as cron's.
    /// </summary>
    OnRequest,
}
