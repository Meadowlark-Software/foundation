# Meadowlark.Foundation.Templates

`dotnet new` templates for a Meadowlark service: a whole repository, and a vertical slice to add to one.

```bash
dotnet new install Meadowlark.Foundation.Templates
dotnet new meadowlark -n Wren --slice Orders --item Order
```

## Repository

`meadowlark` creates a repository named for the product, with its first slice: `--slice` is the slice's plural name, and
`--item` is the name of one item. It holds an API host, a migration job, an Aspire app host, the slice's projects and
tests, architecture tests, CI, and an `AGENTS.md` that maps it. Its `README.md` shows how to create the Angular client
with `@meadowlark-software/schematics` and run everything.

## Slice

`meadowlark-slice` adds a slice to a repository created this way. Run it from the repository root:

```bash
dotnet new meadowlark-slice -n Invoices --item Invoice --product Wren
```

It adds the slice's five projects to the solution and references them from the hosts, then prints the calls to add to
the hosts' `Program.cs` and the commands that update the API document and the client. `dotnet new` asks before it
changes the solution; pass `--allow-scripts yes` to skip the question.

## Package versions

A new repository uses the package versions this release of the templates was tested with. To upgrade every Foundation
package at once, change `MeadowlarkFoundationVersion` in `Directory.Packages.props`.
