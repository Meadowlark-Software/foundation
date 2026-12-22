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

// Static because it holds only one call: each build keeps its state in a run of its own.

/// <summary>
/// Provides a method that builds a service's host in a test with the environment its app host's model gives it, so a
/// setting the app host gives and the host does not read, or a service the host cannot make, fails the test, not the
/// deployment.
/// </summary>
public static partial class ProjectHost
{
    // WebApplication's assembly: a host whose own code uses it is a web host.
    private const string WebHostAssembly = "Microsoft.AspNetCore";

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
    /// <paramref name="entryPoint"/> has no entry point, or one that takes no arguments; or
    /// <see cref="ProjectHostOptions.Values"/> names a variable the app host does not give.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The environment could not be read within <see cref="ProjectHostOptions.Timeout"/>, such as when it is read for
    /// <see cref="DistributedApplicationOperation.Run"/> before the app host has started; or the entry point threw, in which
    /// case the inner exception is what it threw; or the entry point returned without building a host or took longer than
    /// <see cref="ProjectHostOptions.Timeout"/>; or an option validated at startup failed; or the host registers a service
    /// it cannot make, in which case the message names each.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The environment is read with Aspire's <c>ExecutionConfigurationBuilder</c>. Everything the host's composition reads
    /// and checks runs, such as <c>AddSettings</c> and <c>AddWebDefaults</c>, and so do options validated at startup
    /// (<c>ValidateOnStart</c>). The host is not run, so no hosted service starts and nothing is migrated or connected to,
    /// even when the entry point builds its host after this method has given up on it.
    /// </para>
    /// <para>
    /// Each registered service is checked, without being made: that everything its constructor needs is registered, and
    /// that no singleton depends on a scoped service. .NET checks this itself only in Development, so elsewhere such a
    /// service fails when it is first needed. A service made by a factory, an open generic one, and what an endpoint or a
    /// controller asks for are not checked.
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
        // Before the options, whose validation may need what is missing.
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
