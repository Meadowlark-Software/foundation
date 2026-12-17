using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A diagnostic held as values, since a <see cref="Location"/> would keep a compilation alive between edits.</summary>
/// <param name="Id">The rule's ID.</param>
/// <param name="Argument">The text the rule's message is formatted with.</param>
/// <param name="FilePath">The file the diagnostic is in.</param>
/// <param name="Span">Where in the file.</param>
/// <param name="LineSpan">Where in the file, by line.</param>
internal sealed record DiagnosticInfo(string Id, string Argument, string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static DiagnosticInfo At(DiagnosticDescriptor descriptor, Location location, string argument)
    {
        var line = location.GetLineSpan();
        return new DiagnosticInfo(
            Id: descriptor.Id, Argument: argument, FilePath: line.Path, Span: location.SourceSpan, LineSpan: line.Span);
    }

    public Diagnostic ToDiagnostic() =>
        Diagnostic.Create(ActorDiagnostics.ById(Id), Location.Create(FilePath, Span, LineSpan), Argument);
}
