using System.Runtime.CompilerServices;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Checks that a library's registration method registers each of its behavior types, by type rather than with a
/// factory lambda.
/// </summary>
/// <remarks>
/// A behavior type is a class that is not abstract and implements an interface declared among the given types. Only
/// factories for the library's own service types count: the framework registers some of its own with factories. A
/// forward, <c>services.Forward&lt;IService, Implementation&gt;()</c> from <c>Meadowlark.Foundation.Platform</c>, is not
/// a factory lambda: it hands out the instance registered by type, so one instance can serve two interfaces.
/// </remarks>
public sealed class RegistrationCheck : IArchitectureCheck
{
    private readonly IReadOnlyList<Type> _types;
    private readonly Action<IServiceCollection> _register;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check.</summary>
    /// <param name="types">The library's types, such as <c>typeof(X).Assembly.GetTypes()</c>.</param>
    /// <param name="register">Calls the library's registration method, such as <c>services => services.AddPlatformServices()</c>.</param>
    /// <param name="exceptions">Full names of behavior types that need not be registered, and service types allowed a factory.</param>
    public RegistrationCheck(IReadOnlyList<Type> types, Action<IServiceCollection> register, IReadOnlyCollection<string> exceptions)
    {
        _types = types;
        _register = register;
        _exceptions = exceptions;
    }

    /// <inheritdoc/>
    public string Name => "Behavior types are registered by type";

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        _register(services);

        var interfaces = _types.Where(type => type.IsInterface).ToHashSet();
        var behaviors = _types
            .Where(type => type.IsClass && !type.IsAbstract && !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Where(type => type.GetInterfaces().Any(implemented => interfaces.Contains(implemented.IsGenericType ? implemented.GetGenericTypeDefinition() : implemented)))
            .ToList();
        var registered = services.Select(descriptor => descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType)
            .OfType<Type>()
            .ToHashSet();

        var unregistered = behaviors
            .Where(type => !registered.Contains(type))
            .Select(type => Breach(Named(type), "is a behavior type but the registration method does not register it"));
        var own = _types.ToHashSet();
        var factories = services
            .Where(descriptor => own.Contains(descriptor.ServiceType.IsGenericType ? descriptor.ServiceType.GetGenericTypeDefinition() : descriptor.ServiceType))
            .Where(descriptor => descriptor.IsKeyedService ? descriptor.KeyedImplementationFactory is not null : descriptor.ImplementationFactory is not null)
            .Where(descriptor => !descriptor.IsForward())
            .Select(descriptor => Breach(Named(descriptor.ServiceType), "is registered with a factory lambda; register the implementation type, or forward to it with Forward<TService, TImplementation>"));

        return Task.FromResult(new CheckResult
        {
            Check = Name,
            Inspected = [.. behaviors.Select(Named)],
            Violations = KnownExceptions.Apply(unregistered.Concat(factories), _exceptions),
        });
    }

    private static string Named(Type type) => type.FullName ?? type.Name;

    private static Violation Breach(string subject, string message) =>
        new() { Subject = subject, Location = subject, Message = $"{subject} {message}" };
}
