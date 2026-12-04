; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category      | Severity | Notes
--------|---------------|----------|--------------------------------------------------
MF0001  | Naming        | Error    | AbbreviationAnalyzer, abbreviations as words
MF0002  | Design        | Error    | SealedAnalyzer, classes are sealed
MF0003  | Design        | Error    | NullGuardAnalyzer, null is the compiler's to catch
MF0004  | Design        | Error    | TypeShapeAnalyzer, size limits
MF0005  | Documentation | Error    | CitationAnalyzer, code cites no rule
MF0006  | Design        | Error    | PositionalRecordAnalyzer, at most three positional parameters
