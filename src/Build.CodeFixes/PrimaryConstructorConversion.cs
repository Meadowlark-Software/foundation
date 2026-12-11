using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace Meadowlark.Foundation.Build.CodeFixes;

// Turns a class's primary constructor into an ordinary one. A parameter the class's members use becomes a private field,
// readonly unless something assigns it; an initializer that reads a parameter moves into the constructor, after the
// base constructor's call rather than before it; arguments to the base stay its arguments. Every part of a partial class
// is rewritten, and the class's <param> docs move to the constructor.
internal sealed class PrimaryConstructorConversion
{
    private readonly ClassDeclarationSyntax _declaration;
    private readonly INamedTypeSymbol _type;
    private readonly IReadOnlyList<(IParameterSymbol Symbol, ParameterSyntax Syntax)> _parameters;
    private readonly IReadOnlyList<Part> _parts;
    private readonly List<(Part Part, IdentifierNameSyntax Name, IParameterSymbol Parameter)> _uses = [];
    private readonly List<Moved> _moved = [];
    private readonly HashSet<IParameterSymbol> _written = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IParameterSymbol, string> _fields = new(SymbolEqualityComparer.Default);
    private readonly List<IParameterSymbol> _newFields = [];

    private PrimaryConstructorConversion(
        ClassDeclarationSyntax declaration,
        INamedTypeSymbol type,
        IReadOnlyList<(IParameterSymbol Symbol, ParameterSyntax Syntax)> parameters,
        IReadOnlyList<Part> parts)
    {
        _declaration = declaration;
        _type = type;
        _parameters = parameters;
        _parts = parts;
    }

    // Null when the class cannot be converted, such as when a field's name is already taken.
    public static async Task<Solution?> ConvertAsync(Document document, ClassDeclarationSyntax declaration, CancellationToken cancellationToken)
    {
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (declaration.ParameterList is not { } list || model?.GetDeclaredSymbol(declaration, cancellationToken) is not { } type)
        {
            return null;
        }

        var parameters = list.Parameters
            .Select(syntax => (Symbol: model.GetDeclaredSymbol(syntax, cancellationToken), Syntax: syntax))
            .Where(parameter => parameter.Symbol is not null)
            .Select(parameter => (parameter.Symbol!, parameter.Syntax)) // Filtered above.
            .ToList();
        var parts = new List<Part>();
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var partDocument = document.Project.Solution.GetDocument(reference.SyntaxTree);
            var partModel = partDocument is null ? null : await partDocument.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (partDocument is null || partModel is null || await reference.GetSyntaxAsync(cancellationToken).ConfigureAwait(false) is not TypeDeclarationSyntax node)
            {
                return null;
            }

            parts.Add(new Part(partDocument, partModel, node));
        }

        if (parameters.Count != list.Parameters.Count)
        {
            return null;
        }

        var conversion = new PrimaryConstructorConversion(declaration, type, parameters, [.. parts.OrderBy(part => part.Node != declaration)]);
        conversion.Classify(cancellationToken);
        return conversion.NameFields()
            ? await conversion.RewriteAsync(document.Project.Solution, cancellationToken).ConfigureAwait(false)
            : null;
    }

    private void Classify(CancellationToken cancellationToken)
    {
        foreach (var part in _parts)
        {
            foreach (var member in part.Node.Members)
            {
                foreach (var name in member.DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    if (part.Model.GetSymbolInfo(name, cancellationToken).Symbol is not IParameterSymbol symbol
                        || !_parameters.Any(parameter => SymbolEqualityComparer.Default.Equals(parameter.Symbol, symbol)))
                    {
                        continue;
                    }

                    if (InitializerOf(member, name) is { } moved)
                    {
                        AddMoved(part, moved, cancellationToken);
                    }
                    else
                    {
                        _uses.Add((part, name, symbol));
                        if (IsWrite(name))
                        {
                            _written.Add(symbol);
                        }
                    }
                }
            }
        }
    }

    private void AddMoved(Part part, (SyntaxNode Target, SyntaxToken Name, ExpressionSyntax Value) initializer, CancellationToken cancellationToken)
    {
        if (_moved.Any(moved => moved.Target == initializer.Target))
        {
            return;
        }

        // A field initialized with a parameter as it is can stand for that parameter, rather than a second field.
        var copyOf = initializer.Value is IdentifierNameSyntax value
            && initializer.Target is VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax }
            && part.Model.GetDeclaredSymbol(initializer.Target, cancellationToken) is IFieldSymbol field
            && part.Model.GetSymbolInfo(value, cancellationToken).Symbol is IParameterSymbol parameter
            && SymbolEqualityComparer.Default.Equals(field.Type, parameter.Type)
                ? (Parameter: parameter, Field: field)
                : default;
        _moved.Add(new Moved(part, initializer.Target, initializer.Name, initializer.Value, copyOf.Parameter, copyOf.Field));
    }

    private static (SyntaxNode Target, SyntaxToken Name, ExpressionSyntax Value)? InitializerOf(MemberDeclarationSyntax member, SyntaxNode name) =>
        member switch
        {
            BaseFieldDeclarationSyntax field => field.Declaration.Variables
                .Where(variable => variable.Initializer is { } initializer && initializer.Span.Contains(name.Span))
                .Select(variable => ((SyntaxNode)variable, variable.Identifier, variable.Initializer!.Value)) // Filtered above.
                .Cast<(SyntaxNode, SyntaxToken, ExpressionSyntax)?>()
                .FirstOrDefault(),
            PropertyDeclarationSyntax { Initializer: { } initializer } property when initializer.Span.Contains(name.Span) =>
                (property, property.Identifier, initializer.Value),
            _ => null,
        };

    private static bool IsWrite(ExpressionSyntax name) =>
        name.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == name,
            PrefixUnaryExpressionSyntax prefix => prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression),
            PostfixUnaryExpressionSyntax postfix => postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression),
            RefExpressionSyntax => true,
            ArgumentSyntax { Parent: TupleExpressionSyntax tuple } => IsDeconstructionTarget(tuple),
            ArgumentSyntax argument => argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword) || argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword),
            _ => false,
        };

    private static bool IsDeconstructionTarget(TupleExpressionSyntax tuple) =>
        tuple.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == tuple,
            ArgumentSyntax { Parent: TupleExpressionSyntax outer } => IsDeconstructionTarget(outer),
            _ => false,
        };

    private bool NameFields()
    {
        foreach (var parameter in _uses.Select(use => use.Parameter).Distinct(SymbolEqualityComparer.Default).OfType<IParameterSymbol>())
        {
            var copy = _moved.FirstOrDefault(moved => SymbolEqualityComparer.Default.Equals(moved.CopyOf, parameter)
                && (moved.Field is { IsReadOnly: false } || !_written.Contains(parameter)));
            if (copy is not null)
            {
                _fields[parameter] = copy.Name.ValueText;
                continue;
            }

            var name = "_" + char.ToLowerInvariant(parameter.Name[0]) + parameter.Name.Substring(1);
            if (!_type.GetMembers(name).IsEmpty || _fields.ContainsValue(name))
            {
                return false;
            }

            _fields[parameter] = name;
            _newFields.Add(parameter);
        }

        return true;
    }

    private async Task<Solution> RewriteAsync(Solution solution, CancellationToken cancellationToken)
    {
        foreach (var group in _parts.GroupBy(part => part.Document.Id))
        {
            var root = await group.First().Document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (root is not null)
            {
                var rewritten = group.ToDictionary(part => (SyntaxNode)part.Node, part => Rewrite(part, cancellationToken));
                solution = solution.WithDocumentSyntaxRoot(group.Key, root.ReplaceNodes(rewritten.Keys, (original, _) => rewritten[original]));
            }
        }

        return solution;
    }

    private SyntaxNode Rewrite(Part part, CancellationToken cancellationToken)
    {
        var replacements = new Dictionary<SyntaxNode, SyntaxNode>();
        foreach (var (_, name, parameter) in _uses.Where(use => use.Part == part))
        {
            var (target, replacement) = UseReplacement(part.Model, name, _fields[parameter], cancellationToken);
            replacements[target] = replacement;
        }

        foreach (var moved in _moved.Where(moved => moved.Part == part))
        {
            replacements[moved.Target] = moved.Target switch
            {
                VariableDeclaratorSyntax variable => variable.WithIdentifier(variable.Identifier.WithoutTrivia()).WithInitializer(null),
                PropertyDeclarationSyntax property => property
                    .WithAccessorList(property.AccessorList?.WithTrailingTrivia(property.SemicolonToken.TrailingTrivia))
                    .WithInitializer(null)
                    .WithSemicolonToken(default),
                var other => other,
            };
        }

        var node = part.Node.ReplaceNodes(replacements.Keys, (original, _) => replacements[original]);
        return part.Node == _declaration ? WithConstructor((ClassDeclarationSyntax)node) : node;
    }

    // A name inferred from the parameter, as a tuple element's or an anonymous type's member, is written out, so the
    // field's name does not replace it; nameof the parameter becomes the name it gave.
    private static (SyntaxNode Target, SyntaxNode Replacement) UseReplacement(
        SemanticModel model, IdentifierNameSyntax name, string field, CancellationToken cancellationToken)
    {
        var fieldName = SyntaxFactory.IdentifierName(field).WithTriviaFrom(name);
        var bare = SyntaxFactory.IdentifierName(name.Identifier.WithoutTrivia());
        switch (name.Parent)
        {
            case AnonymousObjectMemberDeclaratorSyntax { NameEquals: null } member:
                return (member, member.WithNameEquals(SyntaxFactory.NameEquals(bare)).WithExpression(fieldName).WithAdditionalAnnotations(Formatter.Annotation));
            case ArgumentSyntax { NameColon: null, Parent: TupleExpressionSyntax tuple } argument
                when model.GetTypeInfo(tuple, cancellationToken).ConvertedType is INamedTypeSymbol { IsTupleType: true } converted
                    && converted.TupleElements[tuple.Arguments.IndexOf(argument)].Name == name.Identifier.ValueText:
                return (argument, argument.WithNameColon(SyntaxFactory.NameColon(bare)).WithExpression(fieldName).WithAdditionalAnnotations(Formatter.Annotation));
            case ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } invocation } }:
                return (invocation, SyntaxFactory.LiteralExpression(SyntaxKind.StringLiteralExpression, SyntaxFactory.Literal(name.Identifier.ValueText)).WithTriviaFrom(invocation));
            default:
                return (name, fieldName);
        }
    }

    private ClassDeclarationSyntax WithConstructor(ClassDeclarationSyntax type)
    {
        var list = type.ParameterList!; // Only a class with one is converted.
        var baseType = type.BaseList?.Types.OfType<PrimaryConstructorBaseTypeSyntax>().FirstOrDefault();
        var methodAttributes = type.AttributeLists.Where(attributes => attributes.Target?.Identifier.IsKind(SyntaxKind.MethodKeyword) == true).ToList();
        var (leading, docs) = WithoutParameterDocs(type.GetLeadingTrivia().ToFullString());

        type = type.TypeParameterList is { } typeParameters
            ? type.WithTypeParameterList(typeParameters.WithTrailingTrivia(list.GetTrailingTrivia()))
            : type.WithIdentifier(type.Identifier.WithTrailingTrivia(list.GetTrailingTrivia()));
        type = type.WithParameterList(null);
        if (baseType is not null)
        {
            type = type.ReplaceNode(
                type.BaseList!.Types.OfType<PrimaryConstructorBaseTypeSyntax>().First(), // Found above.
                SyntaxFactory.SimpleBaseType(baseType.Type).WithTriviaFrom(baseType));
        }

        type = type.WithAttributeLists(SyntaxFactory.List(type.AttributeLists.Where(attributes => !methodAttributes.Any(method => method.IsEquivalentTo(attributes)))))
            .WithLeadingTrivia(SyntaxFactory.ParseLeadingTrivia(leading));

        // ParseMemberDeclaration returns null only for text that starts with no member, and each text here starts with one.
        var fields = _newFields.Select(parameter => SyntaxFactory.ParseMemberDeclaration(
            $"private {(_written.Contains(parameter) ? "" : "readonly ")}{Syntax(parameter).Type} {_fields[parameter]};\n")!);
        var constructor = SyntaxFactory.ParseMemberDeclaration(Constructor(list, baseType, methodAttributes, docs))!; // As above.
        // A blank line sets the constructor apart from the fields before it and the member after it.
        var at = type.Members.LastIndexOf(member => member is FieldDeclarationSyntax) + 1;
        var added = fields.ToList();
        if (at > 0 || added.Count > 0)
        {
            constructor = constructor.WithLeadingTrivia(constructor.GetLeadingTrivia().Insert(0, SyntaxFactory.EndOfLine("\n")));
        }

        added.Add(constructor);
        var members = type.Members;
        if (at < members.Count)
        {
            members = members.Replace(members[at], members[at].WithLeadingTrivia(members[at].GetLeadingTrivia().Insert(0, SyntaxFactory.EndOfLine("\n"))));
        }

        return type.WithMembers(members.InsertRange(at, added.Select(member => member.WithAdditionalAnnotations(Formatter.Annotation))));
    }

    private string Constructor(
        ParameterListSyntax list, PrimaryConstructorBaseTypeSyntax? baseType, IReadOnlyList<AttributeListSyntax> attributes, IReadOnlyList<string>? docs)
    {
        var text = new StringBuilder();
        if (docs is not null)
        {
            var cref = _type.TypeParameters.IsEmpty ? _type.Name : $"{_type.Name}{{{string.Join(", ", _type.TypeParameters.Select(parameter => parameter.Name))}}}";
            text.Append("/// <summary>Initializes a new instance of <see cref=\"").Append(cref).Append("\"/>.</summary>\n");
            text.Append(string.Concat(docs.Select(line => line + "\n")));
        }

        text.Append(string.Concat(attributes.Select(attribute => $"[{attribute.Attributes}]\n")));
        text.Append(_type.IsAbstract ? "protected " : "public ").Append(_declaration.Identifier.Text).Append(list.WithoutTrivia());
        text.Append(baseType is null ? "" : $" : base{baseType.ArgumentList.WithoutTrivia()}").Append("\n{\n");
        foreach (var parameter in _newFields)
        {
            text.Append(_fields[parameter]).Append(" = ").Append(Syntax(parameter).Identifier.Text).Append(";\n");
        }

        foreach (var moved in _moved)
        {
            var target = _parameters.Any(parameter => parameter.Symbol.Name == moved.Name.ValueText) ? "this." + moved.Name.Text : moved.Name.Text;
            text.Append(target).Append(" = ").Append(moved.Value.WithoutTrivia()).Append(";\n");
        }

        return text.Append("}\n").ToString();
    }

    // The leading trivia without the <param> elements of the constructor's parameters, and those elements' lines, or null
    // when the class has no documentation comment, and so neither does its constructor.
    private (string Leading, IReadOnlyList<string>? Docs) WithoutParameterDocs(string leading)
    {
        var lines = leading.Split('\n');
        if (!lines.Any(line => line.TrimStart().StartsWith("///", StringComparison.Ordinal)))
        {
            return (leading, null);
        }

        var kept = new List<string>();
        var docs = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].TrimStart();
            if (!_parameters.Any(parameter => line.StartsWith($"/// <param name=\"{parameter.Symbol.Name}\"", StringComparison.Ordinal)))
            {
                kept.Add(lines[index]);
                continue;
            }

            docs.Add(line.TrimEnd('\r'));
            while (!lines[index].Contains("</param>") && !lines[index].TrimEnd('\r').EndsWith("/>", StringComparison.Ordinal) && index + 1 < lines.Length)
            {
                docs.Add(lines[++index].TrimStart().TrimEnd('\r'));
            }
        }

        return (string.Join("\n", kept), docs);
    }

    private ParameterSyntax Syntax(IParameterSymbol parameter) =>
        _parameters.First(candidate => SymbolEqualityComparer.Default.Equals(candidate.Symbol, parameter)).Syntax;

    private sealed class Part
    {
        public Part(Document document, SemanticModel model, TypeDeclarationSyntax node)
        {
            Document = document;
            Model = model;
            Node = node;
        }

        public Document Document { get; }

        public SemanticModel Model { get; }

        public TypeDeclarationSyntax Node { get; }
    }

    // An initializer that reads a parameter, which moves into the constructor; CopyOf is the parameter when the value is
    // that parameter as it is, and Field the field it initializes.
    private sealed class Moved
    {
        public Moved(Part part, SyntaxNode target, SyntaxToken name, ExpressionSyntax value, IParameterSymbol? copyOf, IFieldSymbol? field)
        {
            Part = part;
            Target = target;
            Name = name;
            Value = value;
            CopyOf = copyOf;
            Field = field;
        }

        public Part Part { get; }

        public SyntaxNode Target { get; }

        public SyntaxToken Name { get; }

        public ExpressionSyntax Value { get; }

        public IParameterSymbol? CopyOf { get; }

        public IFieldSymbol? Field { get; }
    }
}
