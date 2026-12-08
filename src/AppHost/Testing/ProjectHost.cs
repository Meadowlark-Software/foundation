using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>
/// Builds a service's host, in a test, with the environment its app host's model gives it, so a key the app host sets
/// and the host does not read stops the test, not the deploy.
/// </summary>
/// <remarks>Static because it holds only one call: each build keeps its state in a run of its own.</remarks>
public static partial class ProjectHost
{
    // WebApplication's assembly: a host whose own code uses it is a web host.
    private const string WebHostAssembly = "Microsoft.AspNetCore";

    /// <summary>
    /// Reads the environment the app host's model gives <paramref name="resource"/>, through Aspire's own
    /// <c>ExecutionConfigurationBuilder</c>, and runs the entry point of <paramref name="entryPoint"/> with it until it has
    /// built its host: everything the host's composition reads and checks, such as <c>AddSettings</c> and
    /// <c>AddWebDefaults</c>, runs, and so do the options checked as the host starts (<c>ValidateOnStart</c>). The host is
    /// not run, so no hosted service starts and nothing is migrated or connected to, even when the entry point builds its
    /// host only after this has given up on it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The variables are given as the configuration the host would read from them: <c>__</c> as <c>:</c>, a variable with
    /// the <c>DOTNET_</c> prefix also without it, and one with the <c>ASPNETCORE_</c> prefix also without it when the host
    /// is a web host, one whose assembly uses <c>Microsoft.AspNetCore</c>, as <c>WebApplication</c> reads them. They are
    /// passed as command-line arguments, so the host reads them from its first line, and the variables of the test
    /// process, which the host still reads, stay as they are for every other test. The host's environment is
    /// <c>Production</c>, as deployed, unless the app host names another, and its content root is the project's directory,
    /// where its <c>appsettings.json</c> is.
    /// </para>
    /// <para>
    /// It is the environment the model gives, not all a deployment gives: what a publisher adds as it deploys, such as
    /// Azure's <c>AZURE_CLIENT_ID</c>, what a <c>PublishAsAzureContainerApp</c> callback changes, what a
    /// <c>BeforeStartEvent</c> subscriber adds, and the arguments <c>WithArgs</c> gives are not included.
    /// </para>
    /// <para>
    /// Published, a value a deployment resolves is the expression it resolves, such as <c>{orders-db.connectionString}</c>.
    /// One that is a port of the resource's own endpoint, such as <c>Health__Port</c>, which <c>WithHealthProbes</c>
    /// gives, is given as the endpoint's target port, or 0, any free port, where the app host leaves it to the deployment.
    /// Give any other the host reads as it is built in <see cref="ProjectHostOptions.Values"/>; a failure names the
    /// variables still holding an expression.
    /// </para>
    /// </remarks>
    /// <param name="resource">The project in the app host's model, such as <c>appHost.Resources.Single(r =&gt; r.Name == "orders-api")</c>.</param>
    /// <param name="entryPoint">The host's assembly, whose entry point builds the host, such as <c>typeof(SomeTypeOfTheHost).Assembly</c>.</param>
    /// <param name="options">The operation to read the environment for and values to give in place of the app host's; null keeps the defaults.</param>
    /// <param name="cancellationToken">Stops waiting for the environment and the entry point.</param>
    /// <returns>The host, built and not run, for the test to dispose.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="entryPoint"/> has no entry point, or one that takes no arguments, or
    /// <see cref="ProjectHostOptions.Values"/> names a variable the app host does not give.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The environment could not be read within <see cref="ProjectHostOptions.Timeout"/>, as when it is read as run before
    /// the app host has started; or the host did not build with it: its entry point threw, such as a settings check's
    /// refusal, which is the inner exception; returned without building a host; took longer than
    /// <see cref="ProjectHostOptions.Timeout"/>; or an option checked as the host starts was refused.
    /// </exception>
    public static Task<IHost> BuildAsync(
        IResourceWithEnvironment resource, Assembly entryPoint, ProjectHostOptions? options = null, CancellationToken cancellationToken = default)
    {
        var name = entryPoint.GetName().Name ?? "The assembly";
        var main = entryPoint.EntryPoint
            ?? throw new ArgumentException($"{name} has no entry point; pass the host's assembly, not a library's.", nameof(entryPoint));
        if (main.GetParameters().Length == 0)
        {
            throw new ArgumentException($"{name}'s entry point takes no arguments, so it cannot be given the environment; give Main its args.", nameof(entryPoint));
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
            : $" Published, {string.Join(", ", unresolved)} hold the expressions a deployment resolves; give one the host reads as it is built in ProjectHostOptions.Values.";

        IHost host;
        try
        {
            host = await new EntryPointRun().RunAsync(entryPoint, arguments, options.Timeout, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new InvalidOperationException($"{failure}: it built no host within {options.Timeout}.", exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException($"{failure}: {exception.Message}{hint}", exception);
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
        // Read as run, a value waits for its endpoint to be allocated, which it never is until the app host starts.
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

        // Aspire reports a cancelled read as the result's exception as often as it throws it.
        if (failure is not null && timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                $"The environment the app host gives {resource.Name} was not read within {options.Timeout}. Read as run, each endpoint it names "
                + "must be allocated, so start the app host first, or read it as published.",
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
                $"The app host gives {resource.Name} no {string.Join(", ", unknown)}, so the host would be given a key a deployment does not give it; "
                + $"it gives {string.Join(", ", given.Keys.Order(StringComparer.Ordinal))}.",
                nameof(options));
        }

        if (options.Operation == DistributedApplicationOperation.Publish)
        {
            FillOwnPorts(resource, given);
        }

        foreach (var (name, value) in options.Values)
        {
            given[name] = value;
        }

        return given;
    }

    // A port of the resource's own endpoint is the one a deployment gives its container: the endpoint's target port, or
    // one the deployment picks, for which any free port stands in.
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
