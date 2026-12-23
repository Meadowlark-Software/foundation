# A test database uses the service's own registration

**Question.** `TestDatabase` configured its context itself, with one property for the names of its tables. Factor sets
that property in 51 test files, and a test that forgets it passes on tables the service does not have. The template
avoided `TestDatabase` and built a host in its tests instead, to get the slice's migrations and repository. How should a
test database be configured?

**Choice.**

- `TestDatabase<TContext>` is an abstract class whose constructor takes the service's registration. A repository derives
  one class for each context.
- The tables come from the context's migrations, or from its model if it has none.
- They are created once for each derived class, in a database that each test's own is copied from.
- `CreateScopeAsync` gives a test the services the registration adds.

Passing the registration to a sealed class at each use was the alternative. It repeats the registration as the property
was repeated, and leaves nothing to keep the created tables by.

**Reason.** What a test runs against is what the service runs against. Postgres copies a database to create any other, so
a copy of the migrated one costs a test no more than an empty one, however many migrations there are.

**Revisit** if a test needs a database whose tables differ from the service's, such as one migrated only part of the way.
