#!/usr/bin/env bash
# Builds and tests what the templates create, against the packages packed into artifacts/: a repository whose first
# slice is renamed, with the client @meadowlark-software/schematics makes for it, then the same repository with a second slice
# added the way its next steps say. Between the two it builds the API's image, with the client's build in it, as the
# app host publishes it, runs it, and checks what it serves. It is the end-to-end check for every package the templates
# use, and needs the network, for packages from nuget.org and npmjs.com, Docker or Podman, and openssl. Last, it packs
# a small library of two packages with the Build package, to check that a package packed at its released version must
# match that release.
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
typescript_config="$(ls "$root"/artifacts/meadowlark-software-typescript-config-*.tgz)"
cli="$(node -p "require('$root/angular/package.json').devDependencies['@angular/cli']")"
hive="$work/hive"
repository="$work/Wren"

# Writes nuget.config in the current folder: Meadowlark.Foundation.* from artifacts/, the rest from nuget.org, and, if
# given, a source's key, its folder and the patterns of the packages taken from it.
write_nuget_config() {
  local sources="" mappings=""
  if (($# > 0)); then
    sources="    <add key=\"$1\" value=\"$2\" />"$'\n'
    mappings="    <packageSource key=\"$1\">"$'\n'
    local pattern
    for pattern in "${@:3}"; do
      mappings+="      <package pattern=\"$pattern\" />"$'\n'
    done
    mappings+="    </packageSource>"$'\n'
  fi
  cat > nuget.config <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="artifacts" value="$root/artifacts" />
${sources}    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="artifacts">
      <package pattern="Meadowlark.Foundation.*" />
    </packageSource>
${mappings}    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOF
}

# Replaces the first of each old text in a file with its new one: replace_in <path> <old> <new> [<old> <new>]...
# Fails, naming the text, when the file no longer holds one, so a change to what it edits shows here.
replace_in() {
  python3 - "$@" <<'EOF'
import sys
path, pairs = sys.argv[1], sys.argv[2:]
with open(path) as file:
    text = file.read()
for old, new in zip(pairs[::2], pairs[1::2]):
    if old not in text:
        raise SystemExit(f"{path} no longer holds {old!r}; update this script to match")
    text = text.replace(old, new, 1)
with open(path, "w") as file:
    file.write(text)
EOF
}

# Packages are not versioned per change, so a cache of their own keeps an earlier pack of the same version out, and
# the build servers are stopped because they keep a package's files by timestamp, which a deterministic pack repeats.
export NUGET_PACKAGES="$work/packages"
dotnet build-server shutdown >/dev/null

dotnet new install "$template" --debug:custom-hive "$hive" >/dev/null
dotnet new meadowlark -n Wren --slice Orders --item Order -o "$repository" --debug:custom-hive "$hive" >/dev/null

cd "$repository"
write_nuget_config

echo "Checking a new repository, whose build, which writes the OpenAPI document, fails nothing and reaches no database"
dotnet build -tl:off > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }
if grep -E 'fail:|Npgsql' "$work/build.log"; then
  echo "Building a new repository logged a failure or reached for Postgres."; exit 1
fi
dotnet test

echo "Checking that the architecture tests fail when the migration job leaves a slice out"
cp src/Persistence.Migrations.Host/Program.cs "$work/MigrationsProgram.cs"
replace_in src/Persistence.Migrations.Host/Program.cs \
  $'using Meadowlark.Wren.Orders.Persistence.DependencyInjection;\n' '' \
  $'        builder.AddOrdersMigration(Database);\n' ''
if dotnet test test/Architecture.Tests > "$work/migrations.log" 2>&1 \
  || ! grep -q 'TheMigrationJobMigratesTheContextOfEveryPersistenceProject' "$work/migrations.log"; then
  cat "$work/migrations.log"; echo "The architecture tests passed, or failed in another test, with no AddOrdersMigration."; exit 1
fi
cp "$work/MigrationsProgram.cs" src/Persistence.Migrations.Host/Program.cs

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
  # Inside the client's folder, so the image the app host builds it in has them too.
  mkdir packages
  cp "$library" "$config" "$schematics" "$typescript_config" packages/
  npm pkg set "dependencies.@meadowlark-software/angular=file:packages/$(basename "$library")" \
    "devDependencies.@meadowlark-software/angular-config=file:packages/$(basename "$config")" \
    "devDependencies.@meadowlark-software/schematics=file:packages/$(basename "$schematics")" \
    "overrides.@meadowlark-software/typescript-config=file:packages/$(basename "$typescript_config")"
  npm install --no-audit --no-fund
  npm run api:types
  npm run check
)

echo "Checking that the API's image serves the client's build, and keeps the API's and the health paths from its pages"
# Aspire's own Dockerfile installs the client's packages from package.json alone, before the rest is copied, so it
# cannot reach the packages from artifacts/; a Dockerfile of the check's own copies them in first.
cat > angular-app/check.Dockerfile <<'EOF'
FROM node:24-slim
WORKDIR /app
COPY . .
RUN npm ci && npm run build
EOF
replace_in src/AppHost/Program.cs '"dist/wren-app/browser");' \
  '"dist/wren-app/browser", new ClientOptions { PublishDockerfile = "../../angular-app/check.Dockerfile" });'
dotnet build src/AppHost -tl:off >/dev/null
# Publishing asks for the hosts the API answers for; given here, the build never waits for an answer.
env Parameters__wren-allowed-hosts=localhost \
  src/AppHost/bin/Debug/net11.0/Meadowlark.Wren.AppHost --operation publish --step build-wren-api > "$work/image.log" 2>&1 \
  || { cat "$work/image.log"; echo "Building the API's image failed."; exit 1; }
runtime="$(command -v docker || command -v podman)"
container="wren-check-$$"
trap '"$runtime" rm -f "$container" >/dev/null 2>&1; "$runtime" rmi wren-api:latest wren-client:latest >/dev/null 2>&1; rm -rf "$work"' EXIT
# Outside development the API starts only with encrypted data protection keys, a sign-in provider and the hosts it
# answers for; neither of the first two is reached here, nor is the database.
openssl req -x509 -newkey rsa:2048 -nodes -keyout "$work/keys.key" -out "$work/keys.crt" -days 1 -subj "/CN=wren-check" 2>/dev/null
openssl pkcs12 -export -out "$work/keys.pfx" -inkey "$work/keys.key" -in "$work/keys.crt" -passout pass:check
chmod 644 "$work/keys.pfx"
"$runtime" run -d --name "$container" -p 127.0.0.1::8080 -v "$work/keys.pfx:/run/secrets/keys.pfx:ro" \
  -e DataProtection__Protection=Certificate -e DataProtection__CertificatePath=/run/secrets/keys.pfx \
  -e DataProtection__CertificatePassword=check -e SignIn__OpenId__Authority=https://sign-in.example.test \
  -e SignIn__OpenId__ClientId=wren -e "AllowedHosts=127.0.0.1;localhost" \
  -e "ConnectionStrings__wren-db=Host=localhost;Database=wren;Username=wren;Password=wren" \
  wren-api:latest >/dev/null
site="http://$("$runtime" port "$container" 8080 | head -n 1)"
for _ in $(seq 1 90); do curl -sf -o /dev/null "$site/" && break; sleep 1; done

# Fails, naming the path and what it was answered, unless the answer has the status and holds the header line given.
expect_answer() {
  local headers
  # A container that stopped answers nothing; its logs then say why.
  headers="$( (curl -s -o /dev/null -D - "$site$1" || true) | tr -d '\r')"
  if ! grep -q "^HTTP/1.1 $2 " <<< "$headers" || ! grep -qiF "$3" <<< "$headers"; then
    "$runtime" logs "$container" 2>&1 | tail -n 40; echo "$1 was answered as below; expected $2 with $3."; echo "$headers"; exit 1
  fi
}
expect_answer / 200 'cache-control: no-cache'
expect_answer /orders 200 'content-type: text/html'
expect_answer /orders 200 'cache-control: no-cache'
expect_answer /api/missing 404 'content-type: application/problem+json'
# No API endpoint answers 200 without a signed-in person; the session's 401 is an API answer all the same.
expect_answer /api/session 401 'cache-control: private, no-store'
expect_answer /health/live 404 'content-type: application/problem+json'
bundle="$(curl -s "$site/" | grep -oE 'main-[A-Za-z0-9_-]{8}\.js' | head -n 1)"
test -n "$bundle" || { echo "The client's page names no hashed main bundle."; exit 1; }
expect_answer "/$bundle" 200 'cache-control: public, max-age=31536000, immutable'
"$runtime" rm -f "$container" >/dev/null

echo "Checking a second slice, with a project file above the repository that it must leave alone"
# What a developer does, as the slice template's instructions say: it adds the projects to the solution and the hosts.
# The SDK's own add-reference step prefers any project file at or above the output folder to the one it is told, so
# the template names its hosts in a command instead, and the stray project here checks that it still does.
printf '<Project />\n' > "$work/Stray.proj"
dotnet new meadowlark-slice -n Invoices --item Invoice --product Wren --allow-scripts yes --debug:custom-hive "$hive" >/dev/null
if [ "$(cat "$work/Stray.proj")" != '<Project />' ]; then
  cat "$work/Stray.proj"; echo "The slice template added references to a project outside the repository."; exit 1
fi
rm "$work/Stray.proj"
replace_in src/Web.Api.Host/Program.cs \
  $'using Meadowlark.Wren.Orders.WebApi;\n' \
  $'using Meadowlark.Wren.Orders.WebApi;\nusing Meadowlark.Wren.Invoices.Persistence.DependencyInjection;\nusing Meadowlark.Wren.Invoices.WebApi;\n' \
  $'builder.AddOrders(Database);\n' $'builder.AddOrders(Database);\nbuilder.AddInvoices(Database);\n' \
  $'api.MapOrders();\n' $'api.MapOrders();\napi.MapInvoices();\n'
replace_in src/Persistence.Migrations.Host/Program.cs \
  $'using Meadowlark.Wren.Orders.Persistence.DependencyInjection;\n' \
  $'using Meadowlark.Wren.Invoices.Persistence.DependencyInjection;\nusing Meadowlark.Wren.Orders.Persistence.DependencyInjection;\n' \
  $'        builder.AddOrdersMigration(Database);\n' \
  $'        builder.AddOrdersMigration(Database);\n        builder.AddInvoicesMigration(Database);\n'
scripts/update-api.sh
dotnet test
(cd angular-app && npx ng generate slice --slice Invoices --item Invoice && npm run check)

echo "Checking that a package packed at its released version must match that release"
build_package="$(ls "$root"/artifacts/Meadowlark.Foundation.Build.*.nupkg)"
build_version="$(basename "$build_package" .nupkg)"
build_version="${build_version#Meadowlark.Foundation.Build.}"
lark="$work/Lark"
mkdir -p "$lark/released" "$lark/Lark" "$lark/Lark.Testing/build"
cd "$lark"
write_nuget_config released "$lark/released" "Lark.*" Lark
cat > Directory.Build.props <<EOF
<Project>
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Authors>Lark</Authors>
    <Description>A package for checking released versions.</Description>
    <!--
      Restore skips the imports of packages, so the Build package's own setting cannot make it download the released
      package to compare with; this repository's files must.
    -->
    <EnablePackageValidation>true</EnablePackageValidation>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Meadowlark.Foundation.Build" Version="$build_version" PrivateAssets="all" />
  </ItemGroup>
</Project>
EOF
cat > Lark/Lark.csproj <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <Version>1.0.0</Version>
  </PropertyGroup>
</Project>
EOF
cat > Lark.Testing/Lark.Testing.csproj <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <Version>1.0.0</Version>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Lark/Lark.csproj" />
    <None Include="build/Lark.Testing.props" Pack="true" PackagePath="build/" />
  </ItemGroup>
</Project>
EOF
printf '<Project />\n' > Lark.Testing/build/Lark.Testing.props
dotnet pack Lark.Testing -o released >/dev/null

# The pack fails, with an error naming what differs, or passes, as the first argument says.
pack_lark() {
  if dotnet pack Lark.Testing -tl:off -o "$lark/packed" > "$work/lark.log" 2>&1; then
    test "$1" = passes || { cat "$work/lark.log"; echo "Packing Lark.Testing passed, but it should fail: $3"; exit 1; }
  else
    test "$1" = fails || { cat "$work/lark.log"; echo "Packing Lark.Testing failed, but it should pass: $3"; exit 1; }
    grep -qF "$2" "$work/lark.log" || { cat "$work/lark.log"; echo "The error did not name '$2'."; exit 1; }
  fi
}

replace_in Lark.Testing/Lark.Testing.csproj '<Version>1.0.0</Version>' \
  '<Version>1.0.0</Version><PackageValidationBaselineVersion>1.0.0</PackageValidationBaselineVersion>'
pack_lark passes "" "naming the released version as the baseline changes nothing the package contains."
printf '<Project>\n  <PropertyGroup />\n</Project>\n' > Lark.Testing/build/Lark.Testing.props
pack_lark fails "Packed but not released: file build/Lark.Testing.props" "a file in build/ changed."
printf '<Project />\n' > Lark.Testing/build/Lark.Testing.props
replace_in Lark/Lark.csproj '<Version>1.0.0</Version>' '<Version>1.1.0</Version>'
pack_lark fails "Packed but not released: dependency Lark 1.1.0 for net11.0, exclude Build,Analyzers. Released but not packed: dependency Lark 1.0.0" \
  "Lark.Testing depends on a newer Lark."
replace_in Lark.Testing/Lark.Testing.csproj '<Version>1.0.0</Version>' '<Version>1.0.1</Version>'
pack_lark passes "" "Lark.Testing's version is raised past the release."

echo "The templates' repository, client and slice build and pass their checks, and a package packed at its released version must match it."
