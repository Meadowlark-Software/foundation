; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------------------------------------------------
MF0011  | Design   | Error    | TypeShapeAnalyzer, a type's lines
MF0012  | Design   | Error    | TypeShapeAnalyzer, a type's methods
MF0013  | Design   | Error    | TypeShapeAnalyzer, a constructor's parameters
MF0014  | Design   | Error    | TypeShapeAnalyzer, a method's lines

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------------------------------------------------
MF0004  | Design   | Error    | TypeShapeAnalyzer, size limits
