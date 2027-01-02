using Aspire.Hosting.Pipelines;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>Represents deployment state that is never kept.</summary>
/// <remarks>
/// Aspire's own writes the passwords that a publish generates to the home folder, beside those of real deployments, and
/// reads those back.
/// </remarks>
internal sealed class NoDeploymentState : IDeploymentStateManager
{
    /// <inheritdoc/>
    public string? StateFilePath => null;

    /// <inheritdoc/>
    public Task<DeploymentStateSection> AcquireSectionAsync(string sectionName, CancellationToken cancellationToken = default) =>
        Task.FromResult(new DeploymentStateSection(sectionName, [], version: 0));

    /// <inheritdoc/>
    public Task SaveSectionAsync(DeploymentStateSection section, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task DeleteSectionAsync(DeploymentStateSection section, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task ClearAllStateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
