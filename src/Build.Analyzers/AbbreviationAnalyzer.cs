using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>
/// Reports a name declared in source that writes an abbreviation in capitals, such as <c>IOException</c> or
/// <c>ParseURL</c>. Names another declaration dictates, overrides and interface implementations, are left alone.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AbbreviationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic's ID.</summary>
    public const string DiagnosticId = "MF0001";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Write abbreviations as words",
        messageFormat: "'{0}' writes the abbreviation '{1}' in capitals; write it as a word, '{2}'",
        category: "Naming",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An abbreviation of two or more letters is written as a word, like Io in IoException, so names "
            + "split into words the same way everywhere.",
        helpLinkUri: "https://github.com/Meadowlark-Software/foundation/blob/main/src/Build/README.md#abbreviations");

    private static readonly SyntaxKind[] DeclarationKinds =
    [
        SyntaxKind.ClassDeclaration,
        SyntaxKind.StructDeclaration,
        SyntaxKind.RecordDeclaration,
        SyntaxKind.RecordStructDeclaration,
        SyntaxKind.InterfaceDeclaration,
        SyntaxKind.EnumDeclaration,
        SyntaxKind.EnumMemberDeclaration,
        SyntaxKind.DelegateDeclaration,
        SyntaxKind.MethodDeclaration,
        SyntaxKind.PropertyDeclaration,
        SyntaxKind.EventDeclaration,
        SyntaxKind.VariableDeclarator,
        SyntaxKind.Parameter,
        SyntaxKind.TypeParameter,
        SyntaxKind.LocalFunctionStatement,
        SyntaxKind.SingleVariableDesignation,
        SyntaxKind.ForEachStatement,
        SyntaxKind.CatchDeclaration,
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, DeclarationKinds);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var identifier = IdentifierOf(context.Node);
        if (identifier.IsKind(SyntaxKind.None) || identifier.IsMissing || IsDictated(context))
        {
            return;
        }

        var name = identifier.ValueText;
        var abbreviation = Abbreviation.FindIn(name, start: IsInterfacePrefixed(context.Node, name) ? 1 : 0);
        if (abbreviation is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule, identifier.GetLocation(), name, abbreviation, Abbreviation.AsWord(abbreviation)));
        }
    }

    private static SyntaxToken IdentifierOf(SyntaxNode node) => node switch
    {
        BaseTypeDeclarationSyntax type => type.Identifier,
        DelegateDeclarationSyntax @delegate => @delegate.Identifier,
        EnumMemberDeclarationSyntax member => member.Identifier,
        MethodDeclarationSyntax method => method.Identifier,
        PropertyDeclarationSyntax property => property.Identifier,
        EventDeclarationSyntax @event => @event.Identifier,
        VariableDeclaratorSyntax variable => variable.Identifier,
        ParameterSyntax parameter => parameter.Identifier,
        TypeParameterSyntax typeParameter => typeParameter.Identifier,
        LocalFunctionStatementSyntax function => function.Identifier,
        SingleVariableDesignationSyntax designation => designation.Identifier,
        ForEachStatementSyntax forEach => forEach.Identifier,
        CatchDeclarationSyntax @catch => @catch.Identifier,
        _ => default,
    };

    // The I of an interface name is a prefix, not a word: IIOChannel abbreviates IO, not IIO.
    private static bool IsInterfacePrefixed(SyntaxNode node, string name) =>
        node is InterfaceDeclarationSyntax && name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]);

    // An override, an interface implementation and their parameters take the names they were given elsewhere.
    private static bool IsDictated(SyntaxNodeAnalysisContext context)
    {
        var member = context.Node switch
        {
            MethodDeclarationSyntax or PropertyDeclarationSyntax or EventDeclarationSyntax => context.Node,
            VariableDeclaratorSyntax { Parent.Parent: EventFieldDeclarationSyntax } => context.Node,
            ParameterSyntax { Parent.Parent: (BaseMethodDeclarationSyntax or IndexerDeclarationSyntax) and var owner } => owner,
            _ => null,
        };

        return member is not null
            && context.SemanticModel.GetDeclaredSymbol(member, context.CancellationToken) is { } symbol
            && (symbol.IsOverride || ImplementsInterface(symbol));
    }

    private static bool ImplementsInterface(ISymbol symbol)
    {
        if (symbol.ContainingType is not { } type)
        {
            return false;
        }

        foreach (var @interface in type.AllInterfaces)
        {
            foreach (var interfaceMember in @interface.GetMembers())
            {
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(interfaceMember), symbol))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
