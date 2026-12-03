using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks that every class that is neither abstract nor static is sealed.</summary>
public sealed class SealedCheck : IArchitectureCheck
{
    private readonly IReadOnlyList<Type> _types;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check over the given types, such as <c>typeof(X).Assembly.GetTypes()</c>.</summary>
    /// <param name="types">The types to inspect; compiler-generated and generated-code types are skipped.</param>
    /// <param name="exceptions">Full names of classes allowed to stay unsealed; each must still be unsealed.</param>
    public SealedCheck(IReadOnlyList<Type> types, IReadOnlyCollection<string> exceptions)
    {
        _types = types;
        _exceptions = exceptions;
    }

    /// <inheritdoc/>
    public string Name => "Classes are sealed";

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var classes = _types.Where(type => type.IsClass && !type.IsAbstract && !IsGenerated(type)).ToList();
        var violations = classes
            .Where(type => !type.IsSealed)
            .Select(type => new Violation
            {
                Subject = Named(type),
                Location = Named(type),
                Message = "is not sealed; seal it, or make it abstract if other types derive from it",
            });
        return Task.FromResult(new CheckResult
        {
            Check = Name,
            Inspected = [.. classes.Select(Named)],
            Violations = KnownExceptions.Apply(violations, _exceptions),
        });
    }

    private static string Named(Type type) => type.FullName ?? type.Name;

    private static bool IsGenerated(Type type) =>
        type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)
        || type.IsDefined(typeof(GeneratedCodeAttribute), inherit: false)
        || type.Name.Contains('<', StringComparison.Ordinal);
}
