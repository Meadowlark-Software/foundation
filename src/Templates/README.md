# Meadowlark.Foundation.Templates

`dotnet new` templates for a Meadowlark service: a whole repository, and a vertical slice to add to one.

```bash
dotnet new install Meadowlark.Foundation.Templates
dotnet new meadowlark -n Wren --slice Orders --item Order
```

Run it in a git repository, or run `git init` afterwards: the architecture tests ask git which files it would commit.

## Repository

`meadowlark` creates a repository named for the product, with its first slice: `--slice` is the slice's plural name, and
`--item` is the name of one item. It holds an API host, a migration job, an Aspire app host, the slice's projects and
tests, architecture tests, CI, a workflow that deploys it to a server with Docker Compose, and an `AGENTS.md` that maps
it. Its `README.md` shows how to create the Angular client with `@meadowlark-software/schematics`, run everything, and
make the first deploy.

## Slice

`meadowlark-slice` adds a slice to a repository created this way. Run it with the repository's own script, which takes
the slice's plural and singular names:

```bash
scripts/add-slice.sh Invoices Invoice
```

The template adds the slice's five projects to the solution and references them from the hosts. The script also calls
the slice from the hosts' `Program.cs`, updates the API document, and adds the client's page. To take those steps
yourself, run `dotnet new meadowlark-slice -n Invoices --item Invoice --product Wren`, which prints them.

## Package versions

A new repository uses the package versions this release of the templates was tested with. To upgrade every Foundation
package at once, change `MeadowlarkFoundationVersion` in `Directory.Packages.props`.
