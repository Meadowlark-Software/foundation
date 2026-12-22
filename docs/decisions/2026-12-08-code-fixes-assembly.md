# Code fixes live in Build.CodeFixes

**Question.** Taking a stricter `MF0006` meant naming about 1,800 calls in one repository with a one-off script. A code
fix lets the next repository do it with "Fix all". Code fixes need `Microsoft.CodeAnalysis.Workspaces`. Should they live
in `Build.Analyzers` or in an assembly of their own?

**Choice.** An assembly of their own, `Meadowlark.Foundation.Build.CodeFixes`, which references `Build.Analyzers` for
its rules' IDs and is packed beside it in the Build package's `analyzers/dotnet/cs/` folder. Like `Build.Analyzers`, it
is not a package of its own.

The alternative was the fixes in `Build.Analyzers`. The compiler loads that assembly in every build and provides only
`Microsoft.CodeAnalysis` and `Microsoft.CodeAnalysis.CSharp`; an analyzer assembly that references Workspaces breaks
where Workspaces is missing, which RS1038 reports.

**Reason.** It is the shape Roslyn's own analyzers ship in: the compiler loads every assembly in the folder but
creates only analyzers, so it never needs the fixes' references, and the IDE and `dotnet format` find the fixes beside
the analyzers they fix.

**Revisit** if the fixes are wanted without the Build package's settings; then publish both assemblies as a package of
their own.
