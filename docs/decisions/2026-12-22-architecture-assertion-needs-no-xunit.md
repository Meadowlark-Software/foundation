# The architecture assertion is in Architecture and needs no xUnit

**Question.** `Architecture.Xunit` was a package for one method, `ArchitectureAssert.PassesAsync`, which every consumer
of `Architecture` needs. It was apart only to keep xUnit out of `Architecture`. Where does the assertion belong?

**Choice.** It is in `Architecture`, and throws an `ArchitectureCheckFailedException` of its own. `Architecture.Xunit` is
no longer published. The versions already on nuget.org stay there.

Giving `Architecture` a reference to `xunit.v3.assert` was the alternative, which would bring xUnit to a repository that
tests with something else.

**Reason.** Every test framework fails a test on any exception and shows its message, which is all the assertion used
xUnit for. `KeptOpenApiDocument` in `Web.Testing` already works this way.

**Revisit** if a test framework comes to treat other exceptions differently from its own assertions.
