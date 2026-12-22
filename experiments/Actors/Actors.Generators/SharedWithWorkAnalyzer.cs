using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports work given to <c>IActorContext.Run</c> that uses the actor, whose handlers go on running beside it.</summary>
/// <remarks>What the actor was constructed with and never changes, such as a client in a readonly field, is safe to use.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SharedWithWorkAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.SharedWithWork];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(
            static found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (call.TargetMethod.Name != "Run" || !ActorTypes.Is(call.TargetMethod.ContainingType, "IActorContext"))
                {
                    return;
                }

                foreach (var used in call.Arguments.SelectMany(argument => argument.Descendants()))
                {
                    if (Shared(used) is { } name)
                    {
                        found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.SharedWithWork, used.Syntax.GetLocation(), name));
                    }
                }
            },
            OperationKind.Invocation);
    }

    /// <returns>What an operation uses that it must not, or <see langword="null"/>.</returns>
    private static string? Shared(IOperation used) => used switch
    {
        // The context is for the handler it was given to; its clock, token and address are safe anywhere.
        IInvocationOperation call when ActorTypes.Is(call.TargetMethod.ContainingType, "IActorContext") => call.TargetMethod.Name,
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => used.Parent switch
        {
            IMemberReferenceOperation member when member.Instance == used =>
                Mutability.IsSafeToShare(member.Member) ? null : member.Member.Name,
            IInvocationOperation call when call.Instance == used => call.TargetMethod.Name,
            _ => "this",
        },
        _ => null,
    };
}
