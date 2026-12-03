using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks that types and methods stay within size limits.</summary>
/// <remarks>
/// Measures each declaration, so the parts of a partial type are measured separately. Records are exempt from the
/// constructor limit, since their parameters are data, not dependencies.
/// </remarks>
public sealed class TypeShapeCheck : IArchitectureCheck
{
    private readonly SourceReader _reader;
    private readonly TypeShapeLimits _limits;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check.</summary>
    /// <param name="sources">The source files to measure.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="exceptions">Names of types, as reported, allowed past a limit; each must still be past one.</param>
    public TypeShapeCheck(SourceSet sources, TypeShapeLimits limits, IReadOnlyCollection<string> exceptions)
    {
        _reader = new SourceReader(sources);
        _limits = limits;
        _exceptions = exceptions;
    }

    /// <inheritdoc/>
    public string Name => "Types and methods stay within size limits";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var inspected = new List<string>();
        var violations = new List<Violation>();
        foreach (var file in await _reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var root = await file.Tree.GetRootAsync(cancellationToken).ConfigureAwait(false);
            foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>().Where(t => t is not InterfaceDeclarationSyntax))
            {
                var name = QualifiedName(type);
                inspected.Add(name);
                violations.AddRange(Measure(file, type, name));
            }
        }

        return new CheckResult
        {
            Check = Name,
            Inspected = inspected,
            Violations = KnownExceptions.Apply(violations, _exceptions),
        };
    }

    private IEnumerable<Violation> Measure(SourceFile file, TypeDeclarationSyntax type, string name)
    {
        var lines = Lines(type);
        if (lines > _limits.MaxTypeLines)
        {
            yield return Breach(file, type, name, $"has {lines} lines; the limit is {_limits.MaxTypeLines}");
        }

        var methods = type.Members.OfType<MethodDeclarationSyntax>().ToList();
        if (methods.Count > _limits.MaxMethods)
        {
            yield return Breach(file, type, name, $"has {methods.Count} methods; the limit is {_limits.MaxMethods}");
        }

        if (type is not RecordDeclarationSyntax)
        {
            var parameters = type.Members.OfType<ConstructorDeclarationSyntax>()
                .Select(constructor => constructor.ParameterList.Parameters.Count)
                .Append(type.ParameterList?.Parameters.Count ?? 0)
                .Max();
            if (parameters > _limits.MaxConstructorParameters)
            {
                yield return Breach(
                    file, type, name, $"has a constructor with {parameters} parameters; the limit is {_limits.MaxConstructorParameters}");
            }
        }

        foreach (var method in type.Members.OfType<BaseMethodDeclarationSyntax>())
        {
            var methodLines = Lines(method);
            if (methodLines > _limits.MaxMethodLines)
            {
                yield return Breach(
                    file, method, name, $"has a {methodLines}-line method; the limit is {_limits.MaxMethodLines}");
            }
        }
    }

    private static Violation Breach(SourceFile file, SyntaxNode node, string name, string message) => new()
    {
        Subject = name,
        Location = file.LineOf(node.GetLocation()),
        Message = $"{name} {message}",
    };

    private static int Lines(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }

    private static string QualifiedName(TypeDeclarationSyntax type)
    {
        var parts = type.AncestorsAndSelf().OfType<BaseTypeDeclarationSyntax>().Select(t => t.Identifier.Text).Reverse();
        var space = type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Select(n => n.Name.ToString()).Reverse();
        return string.Join('.', space.Concat(parts));
    }
}
