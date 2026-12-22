; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-----------------------------------------------------------
ACT001  | Actors   | Error    | ActorGenerator, a case of the protocol has no handler
ACT002  | Actors   | Error    | ActorGenerator, a handler takes a type that is not a case
ACT003  | Actors   | Error    | ActorGenerator, the class cannot have its Receive generated
ACT004  | Actors   | Error    | ActorGenerator, a handler's signature is wrong or repeated
ACT005  | Actors   | Error    | ActorGenerator, a wire protocol holds what cannot cross
ACT006  | Actors   | Error    | ActorGenerator, an actor's state holds what cannot be saved
