using System.Buffers;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Aspire.Hosting.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides an extension method that stops a container app when a flood of traffic would raise its cost.</summary>
public static class FloodShutOffBuilderExtensions
{
    /// <summary>The maximum limit on GB sent, which refuses a number of bytes given by mistake.</summary>
    private const double MaxGb = 1_000_000;

    // What Azure refuses in an action group's name, which a resource ID given by mistake contains.
    private static readonly SearchValues<char> NotInActionGroupNames = SearchValues.Create(":<>+/&%\\?");

    /// <summary>
    /// Writes a Bicep template when the service is published to Azure Container Apps. Once you apply the template, Azure
    /// stops the service's container app when its traffic passes a limit. Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which is not a Container Apps job.</param>
    /// <param name="options">The limits, and the action group to tell.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A limit or warning in <paramref name="options"/> is outside its range.</exception>
    /// <exception cref="ArgumentException">
    /// <see cref="FloodShutOffOptions.ActionGroupName"/> is not a valid name, or is <see langword="null"/> while a warning is set.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Azure bills the data an app sends and the requests it takes, and a pay-as-you-go subscription has no spending limit.
    /// The app stays stopped until someone starts it, and a deployment does not start it. Choose limits well above the app's
    /// busiest six hours.
    /// </para>
    /// <para>
    /// <c>aspire publish</c> writes the template to <c>&lt;name&gt;-flood-shut-off.module.bicep</c> in its output folder, and
    /// <c>aspire deploy</c> does not apply it. Apply it with <c>az deployment group create</c> after the app's first
    /// deployment, and again whenever the options change or the app is created again. It creates a custom role, so whoever
    /// applies it needs the Owner role on the resource group, or Contributor with User Access Administrator.
    /// </para>
    /// <para>
    /// Azure looks at the traffic every five minutes, so the app is stopped some minutes after it passes a limit. The alert
    /// that stopped the app cannot stop it again until the flood is more than six hours old. If you start the app before
    /// then, only the other limit and the warnings watch it.
    /// </para>
    /// <para>
    /// The options are checked whether the app host runs or publishes. The app host throws
    /// <see cref="InvalidOperationException"/> as it starts publishing if the service is published as a job.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> WithFloodShutOff<T>(this IResourceBuilder<T> service, FloodShutOffOptions options)
        where T : IComputeResource
    {
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        Check(options);

        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        // Checked as the app starts, because the resource can be published as a job after this call.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
            PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is AzureContainerAppEnvironmentResource && ContainerAppPipeline.IsJob(service.Resource)
                ? throw new InvalidOperationException(
                    $"'{service.Resource.Name}' is published as a job; WithFloodShutOff expected a container app. Remove the call, because a job takes no requests.")
                : Task.CompletedTask);

        var name = $"write-flood-shut-off-{service.Resource.Name}";
        return service
            .WithPipelineStepFactory(context => PublishTarget.EnvironmentOf(service.Resource, context.PipelineContext.Model.Resources) is AzureContainerAppEnvironmentResource
                ? [
                    new PipelineStep
                    {
                        Name = name,
                        Description = $"Writes the template that stops {service.Resource.Name} in a flood.",
                        Action = step => WriteAsync(step, service.Resource.Name, options),
                        Resource = context.Resource,
                        RequiredBySteps = [WellKnownPipelineSteps.Publish],
                    },
                ]
                : Array.Empty<PipelineStep>())
            .WithPipelineConfiguration(context =>
            {
                if (context.Steps.SingleOrDefault(step => step.Name == name) is not { } write)
                {
                    return;
                }

                // Aspire's step that writes the rest of the Bicep creates the output folder.
                foreach (var azure in context.Model.Resources.OfType<AzureEnvironmentResource>())
                {
                    foreach (var publish in context.GetSteps(azure).Where(step => step.RequiredBySteps.Contains(WellKnownPipelineSteps.Publish)))
                    {
                        write.DependsOn(publish);
                    }
                }
            });
    }

    private static Task WriteAsync(PipelineStepContext step, string appName, FloodShutOffOptions options)
    {
        // Not added to the model, because aspire deploy would then apply it.
        var template = new AzureBicepResource($"{appName}-flood-shut-off", templateString: FloodShutOffTemplate.For(appName, options));
        using var file = template.GetBicepTemplateFile(
            step.Services.GetRequiredService<IPipelineOutputService>().GetOutputDirectory(), deleteTemporaryFileOnDispose: false);
        step.Logger.LogInformation("Wrote {Template}. Apply it with 'az deployment group create'.", file.Path);
        return Task.CompletedTask;
    }

    private static void Check(FloodShutOffOptions options)
    {
        if (!(options.MaxSentInGb is > 0 and <= MaxGb))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), options.MaxSentInGb, "FloodShutOffOptions.MaxSentInGb must be greater than 0 and at most 1,000,000 GB.");
        }

        if (options.MaxRequests <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxRequests, "FloodShutOffOptions.MaxRequests must be greater than 0.");
        }

        if (options.WarnAtSentInGb is { } sent && !(sent > 0 && sent < options.MaxSentInGb))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), sent, $"FloodShutOffOptions.WarnAtSentInGb must be greater than 0 and less than MaxSentInGb, {options.MaxSentInGb} GB, or null for no warning.");
        }

        if (options.WarnAtRequests is { } requests && !(requests > 0 && requests < options.MaxRequests))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), requests, $"FloodShutOffOptions.WarnAtRequests must be greater than 0 and less than MaxRequests, {options.MaxRequests}, or null for no warning.");
        }

        if (options.ActionGroupName is not { } group)
        {
            if (options.WarnAtSentInGb is not null || options.WarnAtRequests is not null)
            {
                throw new ArgumentException("FloodShutOffOptions sets a warning but no ActionGroupName. Name the action group to warn.", nameof(options));
            }
        }
        else if (string.IsNullOrWhiteSpace(group) || group.AsSpan().ContainsAny(NotInActionGroupNames))
        {
            throw new ArgumentException(
                $"FloodShutOffOptions.ActionGroupName is '{group}'; expected the name of an action group, such as 'orders-maintainer', not its resource ID.",
                nameof(options));
        }
    }
}
