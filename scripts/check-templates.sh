#!/usr/bin/env bash
# Builds and tests what the templates create, against the packages packed into artifacts/: a repository whose first
# slice is renamed, with the client @meadowlark-software/schematics makes for it, then the same repository with a second slice
# added the way its next steps say. It is the end-to-end check for every package the templates use, and needs the
# network, for packages from nuget.org and npmjs.com, and Docker or Podman.
# Usage: scripts/check-templates.sh, after dotnet pack -o artifacts and, in angular/, npm run pack.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
# The real path: on macOS the temporary folder is a link, and a project reached by both paths is built twice at once.
work="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$work"' EXIT

template="$(ls "$root"/artifacts/Meadowlark.Foundation.Templates.*.nupkg)"
schematics="$(ls "$root"/artifacts/meadowlark-software-schematics-*.tgz)"
library="$(ls "$root"/artifacts/meadowlark-software-angular-[0-9]*.tgz)"
config="$(ls "$root"/artifacts/meadowlark-software-angular-config-*.tgz)"
cli="$(node -p "require('$root/angular/package.json').devDependencies['@angular/cli']")"
hive="$work/hive"
repository="$work/Wren"

# Packages are not versioned per change, so a cache of their own keeps an earlier pack of the same version out, and
# the build servers are stopped because they keep a package's files by timestamp, which a deterministic pack repeats.
export NUGET_PACKAGES="$work/packages"
dotnet build-server shutdown >/dev/null

dotnet new install "$template" --debug:custom-hive "$hive" >/dev/null
dotnet new meadowlark -n Wren --slice Orders --item Order -o "$repository" --debug:custom-hive "$hive" >/dev/null

cd "$repository"
cat > nuget.config <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="artifacts" value="$root/artifacts" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="artifacts">
      <package pattern="Meadowlark.Foundation.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOF

echo "Checking a new repository"
dotnet build
dotnet test

echo "Checking that the Build package counts xUnit v3 projects as tests"
test "$(dotnet msbuild test/Architecture.Tests/Architecture.Tests.csproj -getProperty:IsTestProject)" = true
test -z "$(dotnet msbuild src/Web.Api.Host/Web.Api.Host.csproj -getProperty:IsTestProject)"

echo "Checking that MeadowlarkCountOnly reports the rules' errors as warnings, and that the next build fails again"
printf 'namespace Meadowlark.Wren.Orders;\n\ninternal class CountOnlyProbe;\n' > src/Orders/CountOnlyProbe.cs
dotnet build -tl:off -p:MeadowlarkCountOnly=true > "$work/count.log" 2>&1 || { cat "$work/count.log"; exit 1; }
grep -q 'warning MF0002' "$work/count.log" || { cat "$work/count.log"; echo "The count reported no MF0002 warning."; exit 1; }
if dotnet build -tl:off > "$work/plain.log" 2>&1 || ! grep -q 'error MF0002' "$work/plain.log"; then
  cat "$work/plain.log"; echo "A normal build after the count did not fail with MF0002."; exit 1
fi
rm src/Orders/CountOnlyProbe.cs
dotnet build

echo "Checking its client"
npx --yes -p "@angular/cli@$cli" -p "$schematics" ng new angular-app --collection @meadowlark-software/schematics \
  --product Wren --slice Orders --item Order --skip-install >/dev/null
(
  cd angular-app
  npm pkg set "dependencies.@meadowlark-software/angular=file:$library" "devDependencies.@meadowlark-software/angular-config=file:$config"
  npm install --no-audit --no-fund
  npm run api:types
  npm run check
)

echo "Checking a second slice"
dotnet new meadowlark-slice -n Invoices --item Invoice --product Wren --debug:custom-hive "$hive" >/dev/null
dotnet sln add --include-references false src/Invoices/Invoices.csproj src/Invoices.Services/Invoices.Services.csproj \
  src/Invoices.Persistence/Invoices.Persistence.csproj src/Invoices.WebApi/Invoices.WebApi.csproj \
  test/Invoices.Tests/Invoices.Tests.csproj >/dev/null
dotnet reference add src/Invoices.Persistence/Invoices.Persistence.csproj src/Invoices.WebApi/Invoices.WebApi.csproj \
  --project src/Web.Api.Host/Web.Api.Host.csproj >/dev/null
dotnet reference add src/Invoices.Persistence/Invoices.Persistence.csproj \
  --project src/Persistence.Migrations.Host/Persistence.Migrations.Host.csproj >/dev/null
python3 - <<'EOF'
def edit(path, *pairs):
    with open(path) as file:
        text = file.read()
    for old, new in pairs:
        if old not in text:
            raise SystemExit(f"{path} no longer holds {old!r}; update this script to match the template")
        text = text.replace(old, new, 1)
    with open(path, "w") as file:
        file.write(text)

edit("src/Web.Api.Host/Program.cs",
     ("using Meadowlark.Wren.Orders.WebApi;\n",
      "using Meadowlark.Wren.Orders.WebApi;\nusing Meadowlark.Wren.Invoices.Persistence.DependencyInjection;\n"
      "using Meadowlark.Wren.Invoices.Services.DependencyInjection;\nusing Meadowlark.Wren.Invoices.WebApi;\n"),
     ("builder.Services.AddOrdersServices();\n", "builder.Services.AddOrdersServices();\nbuilder.Services.AddInvoicesServices();\n"),
     ("    builder.AddOrdersPersistence(Database);\n", "    builder.AddOrdersPersistence(Database);\n    builder.AddInvoicesPersistence(Database);\n"),
     ("api.MapOrders();\n", "api.MapOrders();\napi.MapInvoices();\n"))
edit("src/Persistence.Migrations.Host/Program.cs",
     ("using Meadowlark.Wren.Orders.Persistence.DependencyInjection;\n",
      "using Meadowlark.Wren.Invoices.Persistence.DependencyInjection;\nusing Meadowlark.Wren.Orders.Persistence.DependencyInjection;\n"),
     ("builder.Services.AddOrdersMigration();\n",
      "builder.Services.AddOrdersMigration();\nbuilder.AddInvoicesPersistence(Database);\nbuilder.Services.AddInvoicesMigration();\n"))
edit("AGENTS.md",
     ("| `Web.Api.Host` | `Orders.Persistence`, `Orders.WebApi`;",
      "| `Web.Api.Host` | `Orders.Persistence`, `Orders.WebApi`, `Invoices.Persistence`, `Invoices.WebApi`;"),
     ("| `Persistence.Migrations.Host` | `Orders.Persistence`;", "| `Persistence.Migrations.Host` | `Orders.Persistence`, `Invoices.Persistence`;"),
     ("| `Architecture.Tests` |",
      "| `Invoices` | No project and no package |\n| `Invoices.Services` | `Invoices` |\n"
      "| `Invoices.Persistence` | `Invoices.Services` |\n| `Invoices.WebApi` | `Invoices.Services` |\n"
      "| `Invoices.Tests` | `Invoices.Persistence`, `Invoices.WebApi` |\n| `Architecture.Tests` |"))
edit("test/Architecture.Tests/RepositoryArchitectureTests.cs", ('["Orders"]', '["Orders", "Invoices"]'))
EOF
scripts/update-api.sh
dotnet test
(cd angular-app && npm run check)

echo "The templates' repository, client and slice build and pass their checks."
