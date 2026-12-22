using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.AppHost.Testing;

// Static because it keeps no state: each build keeps its own in a run.

/// <summary>
/// Provides methods that build a service's host in a test with the environment its app host's model gives it.
/// </summary>
/// <remarks>
/// Use it to find settings that the host does not read, and services that it cannot create, before a deployment does.
/// </remarks>
public static partial class ProjectHost
{
    // WebApplication's assembly: a host whose own code uses it is a web host.
    private const string WebHostAssembly = "Microsoft.AspNetCore";

    /// <summary>
    /// Builds the host of <paramref name="entryPoint"/> with the environment that <paramref name="appHost"/> publishes for
    /// the resource named <paramref name="resourceName"/>, without running either.
    /// </summary>
    /// <param name="appHost">The app host's assembly, such as <c>typeof(Projects.AppHost).Assembly</c>.</param>
    /// <param name="resourceName">The name of the project in the app host's model, such as <c>orders-api</c>.</param>
    /// <param name="entryPoint">The host's assembly, whose entry point builds the host, such as <c>typeof(SomeTypeOfTheHost).Assembly</c>.</param>
    /// <param name="options">The options that override the defaults, or <see langword="null"/> to use the defaults.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the built host, which the caller disposes.</returns>
    /// <exception cref="ArgumentException">
    /// <para><paramref name="appHost"/> has no entry point, or its model has no resource named <paramref name="resourceName"/>.</para>
    /// <para>-or-</para>
    /// <para><see cref="ProjectHostOptions.Operation"/> is not <see cref="DistributedApplicationOperation.Publish"/>.</para>
    /// <para>-or-</para>
    /// <para>
    /// <paramref name="entryPoint"/> or <paramref name="options"/> is not valid, as
    /// <see cref="BuildAsync(IResourceWithEnvironment, Assembly, ProjectHostOptions, CancellationToken)"/> says.
    /// </para>
    /// </exception>
    /// <inheritdoc cref="BuildAsync(IResourceWithEnvironment, Assembly, ProjectHostOptions, CancellationToken)" path="/exception[@cref='T:System.InvalidOperationException']"/>
    /// <remarks>
    /// It builds the app host's model as <c>aspire publish</c> does, with
    /// <see cref="ProjectHostOptions.AppHostArguments"/>. To change the model first, or to read the environment of a running
    /// app host, build the app host in the test and pass its resource to
    /// <see cref="BuildAsync(IResourceWithEnvironment, Assembly, ProjectHostOptions, CancellationToken)"/>, whose remarks also
    /// say what is checked.
    /// </remarks>
    public static async Task<IHost> BuildPublishedAsync(
        Assembly appHost, string resourceName, Assembly entryPoint, ProjectHostOptions? options = null, CancellationToken cancellationToken = default)
    {
        var settings = options ?? new ProjectHostOptions();
        if (settings.Operation != DistributedApplicationOperation.Publish)
        {
            throw new ArgumentException(
                "BuildPublishedAsync builds the app host's model as published. For another operation, build the app host in the test and call BuildAsync.",
                nameof(options));
        }

        var program = appHost.EntryPoint?.DeclaringType
            ?? throw new ArgumentException($"{appHost.GetName().Name} has no entry point. Pass the app host's assembly.", nameof(appHost));
        var model = await DistributedApplicationTestingBuilder
            .CreateAsync(program, ["--operation", "publish", .. settings.AppHostArguments], cancellationToken).ConfigureAwait(false);
        await using (model.ConfigureAwait(false))
        {
            return await BuildAsync(ResourceNamed(model.Resources, resourceName), entryPoint, settings, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Builds the host of <paramref name="entryPoint"/> with the environment the app host's model gives
    /// <paramref name="resource"/>, without running it.
    /// </summary>
    /// <param name="resource">The project in the app host's model, such as <c>appHost.Resources.Single(r =&gt; r.Name == "orders-api")</c>.</param>
    /// <param name="entryPoint">The host's assembly, whose entry point builds the host, such as <c>typeof(SomeTypeOfTheHost).Assembly</c>.</param>
    /// <param name="options">The options that override the defaults, or <see langword="null"/> to use the defaults.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the built host, which the caller disposes.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="entryPoint"/> has no entry point, or its entry point takes no arguments; or
    /// <see cref="ProjectHostOptions.Values"/> names a variable the app host does not give, or
    /// <see cref="ProjectHostOptions.DeploymentValues"/> one that it does.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <para>
    /// The environment could not be read, or was not read within <see cref="ProjectHostOptions.Timeout"/>, such as when
    /// it is read for <see cref="DistributedApplicationOperation.Run"/> before the app host has started.
    /// </para>
    /// <para>-or-</para>
    /// <para>The entry point threw an exception, which is the inner exception.</para>
    /// <para>-or-</para>
    /// <para>The entry point did not build a host, or did not build one within <see cref="ProjectHostOptions.Timeout"/>.</para>
    /// <para>-or-</para>
    /// <para>An option validated at startup is not valid.</para>
    /// <para>-or-</para>
    /// <para>The host registers services it cannot create. The message names each one.</para>
    /// </exception>
    /// <remarks>
    /// <para>
    /// The entry point's own checks run, such as those of <c>AddSettings</c> and <c>AddWebDefaults</c>, and options
    /// validated at startup (<c>ValidateOnStart</c>) are checked. The host is not run, so no hosted service starts and
    /// nothing is migrated or connected to, even if the entry point builds its host after this method has timed out.
    /// </para>
    /// <para>
    /// Each registered service is checked without being created: everything its constructor needs must be registered,
    /// and no singleton can depend on a scoped service. By default, .NET checks this only in Development; elsewhere,
    /// such a service fails when it is first needed. Services created by a factory, open generic services, and the
    /// services that an endpoint or a controller requests are not checked.
    /// </para>
    /// <para>
    /// Variables are passed as command-line arguments in the form of configuration keys: <c>__</c> as <c>:</c>, a
    /// <c>DOTNET_</c> variable also without the prefix, and an <c>ASPNETCORE_</c> variable also without it when the host's
    /// assembly uses <c>Microsoft.AspNetCore</c>. The test process's own environment variables are unchanged, and the host
    /// still reads them. The host's environment is <c>Production</c> unless the app host names another, and its content root
    /// is the project's directory, so it reads its own <c>appsettings.json</c>.
    /// </para>
    /// <para>
    /// The environment excludes what a publisher adds as it deploys, such as Azure's <c>AZURE_CLIENT_ID</c>, what a
    /// <c>PublishAsAzureContainerApp</c> callback changes, what a <c>BeforeStartEvent</c> subscriber adds, and the arguments
    /// <c>WithArgs</c> gives.
    /// </para>
    /// <para>
    /// When published, a value a deployment resolves is an expression, such as <c>{orders-db.connectionString}</c>. A port
    /// of the resource's own endpoint, such as <c>Health__Port</c>, is the endpoint's target port, or 0 for any free port
    /// when the app host leaves it to the deployment. Give any other value the host reads while it is built in
    /// <see cref="ProjectHostOptions.Values"/>; a failure names the variables that still hold an expression.
    /// </para>
    /// </remarks>
    public static Task<IHost> BuildAsync(
        IResourceWithEnvironment resource, Assembly entryPoint, ProjectHostOptions? options = null, CancellationToken cancellationToken = default)
    {
        var name = entryPoint.GetName().Name ?? "The assembly";
        var main = entryPoint.EntryPoint
            ?? throw new ArgumentException($"{name} has no entry point. Pass the host's assembly, not a library's.", nameof(entryPoint));
        if (main.GetParameters().Length == 0)
        {
            throw new ArgumentException($"{name}'s entry point takes no arguments. Declare Main with a string[] parameter.", nameof(entryPoint));
        }

        var webHost = entryPoint.GetReferencedAssemblies().Any(reference => reference.Name == WebHostAssembly);
        return BuildAsync(
            resource,
            arguments => main.Invoke(null, BindingFlags.DoNotWrapExceptions, binder: null, [arguments], culture: null),
            new HostShape(name, webHost),
            options ?? new ProjectHostOptions(),
            TimeProvider.System,
            cancellationToken);
    }

    internal static IResourceWithEnvironment ResourceNamed(IEnumerable<IResource> resources, string name)
    {
        var candidates = resources.OfType<IResourceWithEnvironment>().ToList();
        return candidates.SingleOrDefault(resource => string.Equals(resource.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(
                $"The app host has no resource named {name} that takes an environment. It has: "
                + $"{string.Join(", ", candidates.Select(resource => resource.Name).Order(StringComparer.Ordinal))}.",
                nameof(name));
    }

    internal static async Task<IHost> BuildAsync(
        IResourceWithEnvironment resource,
        Func<string[], object?> entryPoint,
        HostShape shape,
        ProjectHostOptions options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var environment = await EnvironmentAsync(resource, options, timeProvider, cancellationToken).ConfigureAwait(false);
        var contentRoot = resource.Annotations.OfType<IProjectMetadata>().LastOrDefault() is { } project
            ? Path.GetDirectoryName(project.ProjectPath)
            : null;
        var arguments = HostArguments.From(environment, contentRoot, shape.WebHost);
        var failure = $"{shape.Name} did not start with the environment the app host gives {resource.Name}";
        var unresolved = environment.Where(variable => variable.Value.Contains('{', StringComparison.Ordinal)).Select(variable => variable.Key)
            .Order(StringComparer.Ordinal).ToList();
        var hint = unresolved.Count == 0
            ? string.Empty
            : $" The values of {string.Join(", ", unresolved)} are expressions that a deployment resolves. Set any that the host reads while it is built in ProjectHostOptions.Values.";

        BuiltHost built;
        try
        {
            built = await new EntryPointRun().RunAsync(entryPoint, arguments, options.Timeout, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new InvalidOperationException($"{failure}: it built no host within {options.Timeout}.", exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException($"{failure}: {exception.Message}{hint}", exception);
        }

        var host = built.Host;
        // Checked before the options, whose validation may need a missing service.
        if (built.UnmakeableServices() is { Count: > 0 } unmakeable)
        {
            host.Dispose();
            throw new InvalidOperationException(
                $"{shape.Name}, built with the environment the app host gives {resource.Name}, registers services it cannot make: {string.Join(" ", unmakeable)}");
        }

        try
        {
            if (host.Services.GetService<IAsyncStartupValidator>() is { } validator)
            {
                await validator.ValidateAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            host.Dispose();
            if (exception is OperationCanceledException)
            {
                throw;
            }

            throw new InvalidOperationException($"{failure}: {exception.Message}{hint}", exception);
        }

        return host;
    }

    private static async Task<IReadOnlyDictionary<string, string>> EnvironmentAsync(
        IResourceWithEnvironment resource, ProjectHostOptions options, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        // For Run, reading a value waits for its endpoint to be allocated, which happens only once the app host starts.
        using var timeout = new CancellationTokenSource(options.Timeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        Exception? failure;
        IExecutionConfigurationResult? configuration = null;
        try
        {
            configuration = await ExecutionConfigurationBuilder.Create(resource)
                .WithEnvironmentVariablesConfig()
                .BuildAsync(new DistributedApplicationExecutionContext(options.Operation), NullLogger.Instance, linked.Token)
                .ConfigureAwait(false);
            failure = configuration.Exception;
        }
        catch (OperationCanceledException cancelled)
        {
            failure = cancelled;
        }

        // Aspire either throws when a read is canceled or reports it as the result's exception.
        if (failure is not null && timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                $"The environment the app host gives {resource.Name} was not read within {options.Timeout}. To read it for "
                + "DistributedApplicationOperation.Run, start the app host first; otherwise, use DistributedApplicationOperation.Publish.",
                failure);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (failure is not null || configuration is null)
        {
            throw new InvalidOperationException($"The environment the app host gives {resource.Name} could not be read.", failure);
        }

        var given = configuration.EnvironmentVariables.ToDictionary(variable => variable.Key, variable => variable.Value, StringComparer.OrdinalIgnoreCase);
        var unknown = options.Values.Keys.Where(name => !given.ContainsKey(name)).Order(StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException(
                $"The app host gives {resource.Name} no {string.Join(", ", unknown)}. In ProjectHostOptions.Values, name only variables it gives: "
                + $"{string.Join(", ", given.Keys.Order(StringComparer.Ordinal))}.",
                nameof(options));
        }

        var already = options.DeploymentValues.Keys.Where(given.ContainsKey).Order(StringComparer.Ordinal).ToList();
        if (already.Count > 0)
        {
            throw new ArgumentException(
                $"The app host gives {resource.Name} {string.Join(", ", already)}. Remove it from ProjectHostOptions.DeploymentValues, "
                + "or set it in ProjectHostOptions.Values to replace what the app host gives.",
                nameof(options));
        }

        if (options.Operation == DistributedApplicationOperation.Publish)
        {
            FillOwnPorts(resource, given);
        }

        foreach (var (name, value) in options.Values.Concat(options.DeploymentValues))
        {
            given[name] = value;
        }

        return given;
    }

    // Replaces a reference to a port of the resource's own endpoint with the endpoint's target port. If the app host
    // sets none, the deployment picks the port, so 0, which means any free port, stands in for it.
    private static void FillOwnPorts(IResource resource, Dictionary<string, string> environment)
    {
        var endpoints = resource.Annotations.OfType<EndpointAnnotation>().ToDictionary(endpoint => endpoint.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in environment.ToList())
        {
            if (OwnPort().Match(value) is { Success: true } match
                && string.Equals(match.Groups["resource"].Value, resource.Name, StringComparison.OrdinalIgnoreCase)
                && endpoints.TryGetValue(match.Groups["endpoint"].Value, out var endpoint))
            {
                environment[name] = (endpoint.TargetPort ?? 0).ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    [GeneratedRegex(@"^\{(?<resource>[^.{}]+)\.bindings\.(?<endpoint>[^.{}]+)\.(?:targetPort|port)\}$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnPort();
}
