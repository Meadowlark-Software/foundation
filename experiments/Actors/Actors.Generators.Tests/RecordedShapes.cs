using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>An <c>ActorShapes.txt</c> that is not on disk.</summary>
internal sealed class RecordedShapes : AdditionalText
{
    private readonly SourceText _text;

    public RecordedShapes(IEnumerable<string> lines)
    {
        _text = SourceText.From(string.Join('\n', lines));
    }

    public override string Path => "ActorShapes.txt";

    public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
}
