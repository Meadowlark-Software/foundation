using System.Reflection;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>
/// Builds a service's host, in a test, with exactly the environment its app host gives it, read from the app host's
/// model, so a key the app host sets and the host does not read stops the test, not the deploy.
/// </summary>
/// <remarks>Static because it holds only one call: each build keeps its state in a run of its own.</remarks>
public static class ProjectHost
{
    /// <summary>
    /// Reads the environment the app host gives <paramref name="resource"/>, through Aspire's own
    /// <c>ExecutionConfigurationBuilder</c>, as its publishers and its run read it, and runs the entry point of <paramref name="entryPoint"/> with it until it
    /// has built its host: everything the host's composition reads and checks, such as <c>AddSettings</c> and
    /// <c>AddWebDefaults</c>, runs, and so do the options checked as the host starts (<c>ValidateOnStart</c>). The host is
    /// not run, so no hosted service starts and nothing is migrated or connected to.
    /// </summary>
    /// <remarks>
    /// The variables are given as the configuration the host would read from them: <c>__</c> as <c>:</c>, and a variable
    /// with the <c>DOTNET_</c> or <c>ASPNETCORE_</c> prefix also without it, as a web host reads it. They are passed as
    /// command-line arguments, so the host reads them from its first line, and the variables of the test process, which
    /// the host still reads, stay as they are for every other test. The host's environment is <c>Production</c>, as
    /// deployed, unless the app host names another, and its content root is the project's directory, where its
    /// <c>appsettings.json</c> is.
    /// </remarks>
    /// <param name="resource">The project in the app host's model, such as <c>appHost.Resources.Single(r =&gt; r.Name == "orders-api")</c>.</param>
    /// <param name="entryPoint">The host's assembly, whose entry point builds the host, such as <c>typeof(SomeTypeOfTheHost).Assembly</c>.</param>
    /// <param name="options">The operation to read the environment for and values to give in place of the app host's; null keeps the defaults.</param>
    /// <param name="cancellationToken">Stops waiting for the entry point.</param>
    /// <returns>The host, built and not run, for the test to dispose.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="entryPoint"/> has no entry point, or <see cref="ProjectHostOptions.Values"/> names a variable the
    /// app host does not give.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The host did not build with that environment: its entry point threw, such as a settings check's refusal, which
    /// is the inner exception; returned without building a host; took longer than <see cref="ProjectHostOptions.Timeout"/>;
    /// or an option checked as the host starts was refused.
    /// </exception>
    public static Task<IHost> BuildAsync(
        IResourceWithEnvironment resource, Assembly entryPoint, ProjectHostOptions? options = null, CancellationToken cancellationToken = default)
    {
        var main = entryPoint.EntryPoint
            ?? throw new ArgumentException($"{entryPoint.GetName().Name} has no entry point; pass the host's assembly, not a library's.", nameof(entryPoint));
        return BuildAsync(
            resource,
            arguments => main.Invoke(null, BindingFlags.DoNotWrapExceptions, binder: null, main.GetParameters().Length == 0 ? null : [arguments], culture: null),
            entryPoint.GetName().Name ?? main.Name,
            options ?? new ProjectHostOptions(),
            TimeProvider.System,
            cancellationToken);
    }

    internal static async Task<IHost> BuildAsync(
        IResourceWithEnvironment resource,
        Func<string[], object?> entryPoint,
        string hostName,
        ProjectHostOptions options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var environment = await EnvironmentAsync(resource, options, cancellationToken).ConfigureAwait(false);
        var contentRoot = resource.Annotations.OfType<IProjectMetadata>().LastOrDefault() is { } project
            ? Path.GetDirectoryName(project.ProjectPath)
            : null;
        var arguments = HostArguments.From(environment, contentRoot);
        var failure = $"{hostName} did not start with the environment the app host gives {resource.Name}";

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
            throw new InvalidOperationException($"{failure}: {exception.Message}", exception);
        }

        try
        {
            if (host.Services.GetService<IAsyncStartupValidator>() is { } validator)
            {
                await validator.ValidateAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is OptionsValidationException or AggregateException)
        {
            host.Dispose();
            throw new InvalidOperationException($"{failure}: {exception.Message}", exception);
        }

        return host;
    }

    private static async Task<IReadOnlyDictionary<string, string>> EnvironmentAsync(
        IResourceWithEnvironment resource, ProjectHostOptions options, CancellationToken cancellationToken)
    {
        var configuration = await ExecutionConfigurationBuilder.Create(resource)
            .WithEnvironmentVariablesConfig()
            .BuildAsync(new DistributedApplicationExecutionContext(options.Operation), NullLogger.Instance, cancellationToken)
            .ConfigureAwait(false);
        if (configuration.Exception is { } exception)
        {
            throw new InvalidOperationException($"The environment the app host gives {resource.Name} could not be read: {exception.Message}", exception);
        }

        var given = configuration.EnvironmentVariables.ToDictionary(variable => variable.Key, variable => variable.Value, StringComparer.Ordinal);
        var unknown = options.Values.Keys.Where(name => !given.ContainsKey(name)).Order(StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException(
                $"The app host gives {resource.Name} no {string.Join(", ", unknown)}, so the host would be given a key a deployment does not give it; "
                + $"it gives {string.Join(", ", given.Keys.Order(StringComparer.Ordinal))}.",
                nameof(options));
        }

        foreach (var (name, value) in options.Values)
        {
            given[name] = value;
        }

        return given;
    }
}
