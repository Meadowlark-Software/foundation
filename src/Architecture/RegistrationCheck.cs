using System.Reflection;
using System.Runtime.CompilerServices;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Checks that a library's registration method registers each of its behavior types, by type rather than with a
/// factory lambda.
/// </summary>
/// <remarks>
/// A behavior type is a class, not a record, that is not abstract and implements an interface declared among the given types. Only
/// factories for the library's own service types count: the framework registers some of its own with factories. A
/// forward, <c>services.Forward&lt;IService, Implementation&gt;()</c> from <c>Meadowlark.Foundation.Platform</c>, is not
/// a factory lambda: it hands out the instance registered by type, so one instance can serve two interfaces. Nor is a
/// typed client, <c>services.AddHttpClient&lt;IPriceSource, HttpPriceSource&gt;()</c>: the framework always registers one
/// through a factory of its own, which gives the client its <c>HttpClient</c>, so it counts as registered by type, and
/// so do the implementations of the interface it is registered as. Nor need a type a factory makes be registered: an
/// implementation of one of the library's interfaces counts as registered when a public method of a registered type
/// returns that interface, or a task of it, as a factory does that makes a reader for a path given at run time. The
/// factory is what is injected, and it is checked like any other type.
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
            .Where(type => type.IsClass && !type.IsAbstract && !IsRecord(type) && !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Where(type => type.GetInterfaces().Any(implemented => interfaces.Contains(implemented.IsGenericType ? implemented.GetGenericTypeDefinition() : implemented)))
            .ToList();
        var typedClients = services.Where(IsTypedClient).Select(descriptor => descriptor.ServiceType).ToList();
        var registered = services.Select(descriptor => descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType)
            .OfType<Type>()
            .Concat(behaviors.Where(type => typedClients.Any(client => client.IsAssignableFrom(type))))
            .ToHashSet();
        AddMade(registered, behaviors, interfaces);

        var unregistered = behaviors
            .Where(type => !registered.Contains(type))
            .Select(type => Violation.Of(Named(type), "is a behavior type but the registration method does not register it"));
        var own = _types.ToHashSet();
        var factories = services
            .Where(descriptor => own.Contains(descriptor.ServiceType.IsGenericType ? descriptor.ServiceType.GetGenericTypeDefinition() : descriptor.ServiceType))
            .Where(descriptor => descriptor.IsKeyedService ? descriptor.KeyedImplementationFactory is not null : descriptor.ImplementationFactory is not null)
            .Where(descriptor => !descriptor.IsForward() && !IsTypedClient(descriptor))
            .Select(descriptor => Violation.Of(Named(descriptor.ServiceType), "is registered with a factory lambda; register the implementation type, or forward to it with Forward<TService, TImplementation>"));

        return Task.FromResult(new CheckResult
        {
            Check = Name,
            Inspected = [.. behaviors.Select(Named)],
            Violations = KnownExceptions.Apply(unregistered.Concat(factories), _exceptions),
        });
    }

    private static string Named(Type type) => type.FullName ?? type.Name;

    // Adds the behaviors that implement an interface a registered type's public method returns, and again for what
    // those make in turn, until nothing new is found.
    private static void AddMade(HashSet<Type> registered, IReadOnlyList<Type> behaviors, HashSet<Type> interfaces)
    {
        var searched = new HashSet<Type>();
        var made = new HashSet<Type>();
        while (registered.Except(searched).ToList() is { Count: > 0 } toSearch)
        {
            searched.UnionWith(toSearch);
            made.UnionWith(toSearch
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                .Select(method => Unwrapped(method.ReturnType))
                .Where(returned => returned.IsInterface && interfaces.Contains(returned.IsGenericType ? returned.GetGenericTypeDefinition() : returned)));
            registered.UnionWith(behaviors.Where(type => made.Any(product => Implements(type, product))));
        }
    }

    private static Type Unwrapped(Type returned) =>
        returned.IsGenericType && (returned.GetGenericTypeDefinition() == typeof(Task<>) || returned.GetGenericTypeDefinition() == typeof(ValueTask<>))
            ? returned.GetGenericArguments()[0]
            : returned;

    private static bool Implements(Type type, Type made) =>
        made.IsGenericTypeDefinition
            ? type.GetInterfaces().Any(implemented => implemented.IsGenericType && implemented.GetGenericTypeDefinition() == made)
            : made.IsAssignableFrom(type);

    // AddHttpClient registers a typed client with a factory declared in Microsoft.Extensions.Http, which this package
    // does not reference, so the assembly is known by its name.
    private static bool IsTypedClient(ServiceDescriptor descriptor) =>
        !descriptor.IsKeyedService
        && descriptor.ImplementationFactory?.Method.DeclaringType?.Assembly.GetName().Name == "Microsoft.Extensions.Http";

    // A record is data, as MF0007 treats it, even when it implements an interface; the compiler gives every record class
    // this clone method.
    private static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null;
}
