using System.Reflection;
using System.Runtime.CompilerServices;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Represents a check that a library's registration method registers each of its behavior types by type, rather than with
/// a factory lambda.
/// </summary>
/// <remarks>
/// <para>
/// A behavior type is a non-abstract class, not a record, that implements an interface declared among the given types.
/// Only factories for the library's own service types are reported. These count as registered by type:
/// </para>
/// <list type="bullet">
/// <item><description>
/// A forward, <c>services.Forward&lt;IService, Implementation&gt;()</c> from <c>Meadowlark.Foundation.Platform</c>, and
/// the implementation it forwards to.
/// </description></item>
/// <item><description>
/// A typed client, <c>services.AddHttpClient&lt;IPriceSource, HttpPriceSource&gt;()</c>, and the implementations of its
/// service type.
/// </description></item>
/// <item><description>
/// An implementation of one of the library's interfaces that a public method of a registered type returns, directly or
/// as a task, and a behavior type such a method returns by its own class. The factory itself is checked like any other
/// type.
/// </description></item>
/// <item><description>
/// A delegate, which may be registered with a lambda; what it returns counts as made by a factory.
/// </description></item>
/// <item><description>
/// A behavior type that one of the given composers constructs, in its own code or its lambdas. A composer that constructs
/// no behavior type is reported.
/// </description></item>
/// </list>
/// <para>
/// A singleton or scoped type registered by type for two services is reported, because the container creates an instance
/// for each. Register it once by its own type and forward each interface to it.
/// </para>
/// </remarks>
public sealed class RegistrationCheck : IArchitectureCheck
{
    private readonly IReadOnlyList<Type> _types;
    private readonly Action<IServiceCollection> _register;
    private readonly IReadOnlyCollection<Type> _composers;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Initializes a new instance of the <see cref="RegistrationCheck"/> class.</summary>
    /// <param name="types">The library's types, such as <c>typeof(X).Assembly.GetTypes()</c>.</param>
    /// <param name="register">An action that calls the library's registration method, such as <c>services => services.AddPlatformServices()</c>.</param>
    /// <param name="exceptions">
    /// The full names of behavior types that need not be registered, and of service types allowed a factory. An exception
    /// that no longer applies is reported.
    /// </param>
    public RegistrationCheck(IReadOnlyList<Type> types, Action<IServiceCollection> register, IReadOnlyCollection<string> exceptions)
        : this(types, register, [], exceptions)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RegistrationCheck"/> class for a library whose composers construct some behavior types.</summary>
    /// <param name="types">The library's types, such as <c>typeof(X).Assembly.GetTypes()</c>.</param>
    /// <param name="register">An action that calls the library's registration method, such as <c>services => services.AddPlatformServices()</c>.</param>
    /// <param name="composers">The types that construct other behavior types, from this library or one that uses it.</param>
    /// <param name="exceptions">
    /// The full names of behavior types that need not be registered, and of service types allowed a factory. An exception
    /// that no longer applies is reported.
    /// </param>
    public RegistrationCheck(
        IReadOnlyList<Type> types,
        Action<IServiceCollection> register,
        IReadOnlyCollection<Type> composers,
        IReadOnlyCollection<string> exceptions)
    {
        _types = types;
        _register = register;
        _composers = composers;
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
            .Where(type => type.GetInterfaces().Any(implemented => interfaces.Contains(Definition(implemented))))
            .ToList();
        var typedClients = services.Where(IsTypedClient).Select(descriptor => descriptor.ServiceType).ToList();
        var registered = services.Select(descriptor => descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType)
            .OfType<Type>()
            .Concat(behaviors.Where(type => typedClients.Any(client => client.IsAssignableFrom(type))))
            .ToHashSet();
        var composed = _composers.ToDictionary(
            composer => composer,
            composer => ConstructedTypes.By(composer).Select(Definition).Intersect(behaviors).ToList());
        registered.UnionWith(composed.Values.SelectMany(types => types));
        registered.UnionWith(services.Select(descriptor => descriptor.ServiceType).Where(IsDelegate));
        AddMade(registered, behaviors, interfaces);

        var unregistered = behaviors
            .Where(type => !registered.Contains(type))
            .Select(type => Violation.Of(Named(type), "is a behavior type but the registration method does not register it"));
        var idle = composed
            .Where(pair => pair.Value.Count == 0)
            .Select(pair => Violation.Of(Named(pair.Key), "is listed as a composer but constructs none of these behavior types; remove it from the list"));
        var own = _types.ToHashSet();
        var factories = services
            .Where(descriptor => own.Contains(Definition(descriptor.ServiceType)) && !IsDelegate(descriptor.ServiceType))
            .Where(descriptor => descriptor.IsKeyedService ? descriptor.KeyedImplementationFactory is not null : descriptor.ImplementationFactory is not null)
            .Where(descriptor => !descriptor.IsForward() && !IsTypedClient(descriptor))
            .Select(descriptor => Violation.Of(Named(descriptor.ServiceType), "is registered with a factory lambda; register the implementation type, or forward to it with Forward<TService, TImplementation>"));

        var twice = services
            .Where(descriptor => !descriptor.IsKeyedService && descriptor.Lifetime != ServiceLifetime.Transient)
            .Where(descriptor => descriptor.ImplementationType is { } implementation && own.Contains(Definition(implementation)))
            .GroupBy(descriptor => descriptor.ImplementationType!, descriptor => descriptor.ServiceType) // Null ones are left out above.
            .Select(group => (Type: group.Key, Services: group.Distinct().ToList()))
            .Where(registration => registration.Services.Count > 1)
            .Select(registration => Violation.Of(
                Named(registration.Type),
                $"is registered by type as {string.Join(" and ", registration.Services.Select(Named))}, which makes an instance for each; "
                + "register it once by its own type, and forward each interface to it with Forward<TService, TImplementation>"));

        return Task.FromResult(new CheckResult
        {
            Check = Name,
            Inspected = [.. behaviors.Select(Named)],
            Violations = KnownExceptions.Apply(unregistered.Concat(idle).Concat(factories).Concat(twice), _exceptions),
        });
    }

    private static string Named(Type type) => type.FullName ?? type.Name;

    private static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    private static bool IsDelegate(Type type) => type.IsSubclassOf(typeof(Delegate));

    // Adds the behaviors that a registered type's public method returns, by an interface of theirs or by their own class,
    // and again for what those make in turn, until nothing new is found. A delegate's only method of its own is Invoke.
    private static void AddMade(HashSet<Type> registered, IReadOnlyList<Type> behaviors, HashSet<Type> interfaces)
    {
        var searched = new HashSet<Type>();
        var made = new HashSet<Type>();
        while (registered.Except(searched).ToList() is { Count: > 0 } toSearch)
        {
            searched.UnionWith(toSearch);
            made.UnionWith(toSearch
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                .Select(method => Unwrapped(method.ReturnType)));
            registered.UnionWith(behaviors.Where(type => made.Any(product =>
                product.IsInterface ? interfaces.Contains(Definition(product)) && Implements(type, product) : Definition(product) == type)));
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
