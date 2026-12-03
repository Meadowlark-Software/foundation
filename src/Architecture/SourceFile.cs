using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Architecture;

/// <summary>A parsed source file and its path relative to the repository root.</summary>
internal sealed record SourceFile(string Path, SyntaxTree Tree)
{
    public string LineOf(Location location) => $"{Path}:{location.GetLineSpan().StartLinePosition.Line + 1}";
}
