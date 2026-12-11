; Shipped analyzer releases
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.3.0

### New Rules

Rule ID | Category      | Severity | Notes
--------|---------------|----------|--------------------------------------------------
MF0001  | Naming        | Error    | AbbreviationAnalyzer, abbreviations as words
MF0002  | Design        | Error    | SealedAnalyzer, classes are sealed
MF0003  | Design        | Error    | NullGuardAnalyzer, null is the compiler's to catch
MF0004  | Design        | Error    | TypeShapeAnalyzer, size limits
MF0005  | Documentation | Error    | CitationAnalyzer, code cites no rule
MF0006  | Design        | Error    | PositionalRecordAnalyzer, at most three positional parameters
MF0007  | Naming        | Error    | ImplementationNameAnalyzer, implementations named for their mechanism
MF0008  | Design        | Error    | PrimaryConstructorAnalyzer, no state in primary constructor parameters
MF0009  | Design        | Error    | StaticStateAnalyzer, no mutable static state

## Release 0.5.0

### New Rules

Rule ID | Category      | Severity | Notes
--------|---------------|----------|--------------------------------------------------
MF0010  | Documentation | Error    | CitationAnalyzer, code cites no plan or decision

## Release 0.11.0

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

## Release 0.12.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------------------------------------------------
MF0015  | Design   | Error    | TypeShapeAnalyzer, a size ceiling above the code
