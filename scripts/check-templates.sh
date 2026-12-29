#!/usr/bin/env bash
# Builds and tests what the templates create, against the packages in artifacts/. It is the end-to-end check for every
# package the templates use:
# 1. Creates a repository with a renamed first slice, and its client with @meadowlark-software/schematics, and checks
#    both.
# 2. Publishes the app host to Docker Compose and checks the API's settings.
# 3. Builds the API's image, with the client's build in it, as the app host publishes it, runs it, and checks what it
#    serves.
# 4. Adds a second slice with the repository's own script, and checks the repository and client again.
# Checks that do not need each other's results run at the same time, each on its own files. The output of each is shown
# when it ends, and a failure's is shown last.
# It needs Docker or Podman, openssl, and the network, for packages from nuget.org and npmjs.com.
# Usage: scripts/check-templates.sh, after dotnet pack -o artifacts and, in angular/, npm run pack.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
runtime="$(command -v docker || command -v podman)" || { echo "This script needs Docker or Podman."; exit 1; }
# The real path: on macOS the temporary folder is a link, and a project reached by both paths is built twice at once.
work="$(cd "$(mktemp -d)" && pwd -P)"
parts=""
container="wren-check-$$"

# Stops the parts that still run, so none writes to a folder that is being removed.
clean_up() {
  local part
  for part in $parts; do kill -- "-$part" 2>/dev/null || true; done
  # Bash reports each part it stopped, which would hide the failure's message.
  { wait; } 2>/dev/null
  "$runtime" rm -f "$container" >/dev/null 2>&1 || true
  "$runtime" rmi wren-api:latest wren-client:latest >/dev/null 2>&1 || true
  rm -rf "$work"
}
trap clean_up EXIT

template="$(ls "$root"/artifacts/Meadowlark.Foundation.Templates.*.nupkg)"
schematics="$(ls "$root"/artifacts/meadowlark-software-schematics-*.tgz)"
library="$(ls "$root"/artifacts/meadowlark-software-angular-[0-9]*.tgz)"
config="$(ls "$root"/artifacts/meadowlark-software-angular-config-*.tgz)"
typescript_config="$(ls "$root"/artifacts/meadowlark-software-typescript-config-*.tgz)"
cli="$(node -p "require('$root/angular/package.json').devDependencies['@angular/cli']")"
hive="$work/hive"
# The checks of the repository break its files on purpose, so the client and the image are checked beside copies of it.
repository="$work/repository/Wren"
client="$work/client/angular-app"
image_repository="$work/image/Wren"
mkdir "$work/repository" "$work/client" "$work/image" "$work/parts"

# Says what is checked from here on, and after how many seconds: checking <what>
checking() {
  echo "[$SECONDS s] Checking $1"
  echo "$1" > "$work/parts/${part:-main}.checking"
}

# Runs a function at the same time as the rest of the script: start <part> <function>
start() {
  local part="$1"
  # Job control gives the part a process group of its own, so clean_up can stop what it started too.
  set -m
  "$2" > "$work/parts/$part.log" 2>&1 < /dev/null &
  set +m
  echo "$!" > "$work/parts/$part.pid"
  parts="$parts $! "
}

# Waits for parts, showing the output of each. Stops the script at the first that failed, naming the check:
# finish <part>...
finish() {
  local part pid status
  for part in "$@"; do
    pid="$(cat "$work/parts/$part.pid")"
    status=0
    wait "$pid" || status=$?
    parts="${parts/ $pid /}"
    cat "$work/parts/$part.log"
    if [ "$status" -ne 0 ]; then
      echo "Failed with exit code $status while checking $(cat "$work/parts/$part.checking")."; exit 1
    fi
  done
}

# Writes nuget.config in the current folder: Meadowlark.Foundation.* from artifacts/, the rest from nuget.org.
write_nuget_config() {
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
}

# Replaces the first of each old text in a file with its new one: replace_in <path> <old> <new> [<old> <new>]...
# Fails, naming the old text, when the file no longer holds it.
replace_in() {
  python3 - "$@" <<'EOF'
import sys
path, pairs = sys.argv[1], sys.argv[2:]
with open(path) as file:
    text = file.read()
for old, new in zip(pairs[::2], pairs[1::2]):
    if old not in text:
        raise SystemExit(f"{path} no longer holds {old!r}. Update this script to match.")
    text = text.replace(old, new, 1)
with open(path, "w") as file:
    file.write(text)
EOF
}

# Packages are not versioned per change, so a separate cache keeps out an earlier pack of the same version. The build
# servers are stopped because they cache a package's files by timestamp, which a deterministic pack repeats.
export NUGET_PACKAGES="$work/packages"
dotnet build-server shutdown >/dev/null

check_repository() {
  cd "$repository"
  checking "that a new repository passes its tests, and that its build logs no failure and reaches no database"
  dotnet build -tl:off > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }
  if grep -E 'fail:|Npgsql' "$work/build.log"; then
    echo "Building a new repository logged a failure or tried to reach Postgres."; exit 1
  fi
  dotnet test --no-build

  checking "that the architecture tests fail when the migration job and the API leave a slice out"
  cp src/Persistence.Migrations.Host/Program.cs "$work/MigrationsProgram.cs"
  cp src/Web.Api.Host/Program.cs "$work/ApiProgram.cs"
  cp openapi/wren-api.json "$work/wren-api.json"
  replace_in src/Persistence.Migrations.Host/Program.cs \
    $'using Meadowlark.Wren.Orders.Persistence.DependencyInjection;\n' '' \
    $'        builder.AddOrdersMigration(Database);\n' ''
  replace_in src/Web.Api.Host/Program.cs $'using Meadowlark.Wren.Orders.WebApi;\n' '' $'api.MapOrders();\n' ''
  if dotnet test test/Architecture.Tests > "$work/omitted.log" 2>&1 \
    || ! grep -q 'TheMigrationJobMigratesTheContextOfEveryPersistenceProject' "$work/omitted.log" \
    || ! grep -q 'does not call api.MapOrders()' "$work/omitted.log"; then
    cat "$work/omitted.log"; echo "The architecture tests did not name both the missing AddOrdersMigration and MapOrders."; exit 1
  fi
  cp "$work/MigrationsProgram.cs" src/Persistence.Migrations.Host/Program.cs
  cp "$work/ApiProgram.cs" src/Web.Api.Host/Program.cs
  cp "$work/wren-api.json" openapi/wren-api.json

  checking "that the Build package counts xUnit v3 projects as tests"
  test "$(dotnet msbuild test/Architecture.Tests/Architecture.Tests.csproj -getProperty:IsTestProject)" = true
  test -z "$(dotnet msbuild src/Web.Api.Host/Web.Api.Host.csproj -getProperty:IsTestProject)"

  checking "that MeadowlarkCountOnly reports the rules' errors as warnings, and that the next build fails again"
  printf 'namespace Meadowlark.Wren.Orders;\n\ninternal class CountOnlyProbe;\n' > src/Orders/CountOnlyProbe.cs
  dotnet build -tl:off -p:MeadowlarkCountOnly=true > "$work/count.log" 2>&1 || { cat "$work/count.log"; exit 1; }
  grep -q 'warning MF0002' "$work/count.log" || { cat "$work/count.log"; echo "The count reported no MF0002 warning."; exit 1; }
  if dotnet build -tl:off > "$work/plain.log" 2>&1 || ! grep -q 'error MF0002' "$work/plain.log"; then
    cat "$work/plain.log"; echo "A normal build after the count did not fail with MF0002."; exit 1
  fi
  # The second slice's check builds the repository without it.
  rm src/Orders/CountOnlyProbe.cs
}

create_client() {
  checking "that the schematics create a client, and that its packages install"
  cd "$work/client"
  npx --yes -p "@angular/cli@$cli" -p "$schematics" ng new angular-app --collection @meadowlark-software/schematics \
    --product Wren --slice Orders --item Order --skip-install >/dev/null
  cd "$client"
  # Inside the client's folder, so the image the app host builds the client in has them too.
  mkdir packages
  cp "$library" "$config" "$schematics" "$typescript_config" packages/
  npm pkg set "dependencies.@meadowlark-software/angular=file:packages/$(basename "$library")" \
    "devDependencies.@meadowlark-software/angular-config=file:packages/$(basename "$config")" \
    "devDependencies.@meadowlark-software/schematics=file:packages/$(basename "$schematics")" \
    "overrides.@meadowlark-software/typescript-config=file:packages/$(basename "$typescript_config")"
  npm install --no-audit --no-fund
}

check_client() {
  checking "its client"
  cd "$client"
  npm run check
}

check_image() {
  cd "$image_repository"
  checking "that the app host, published to Docker Compose, gives the API the settings it refuses to start without"
  # Settings given to the client instead would be lost without an error, because the client is not deployed.
  cp src/AppHost/Program.cs "$work/AppHostProgram.cs"
  replace_in src/AppHost/Program.cs 'await builder.Build().RunAsync();' \
    $'builder.AddDockerComposeEnvironment("wren-env").WithDashboard(false);\n\nawait builder.Build().RunAsync();'
  dotnet build src/AppHost -tl:off > "$work/compose.log" 2>&1 || { cat "$work/compose.log"; exit 1; }
  src/AppHost/bin/Debug/net11.0/Meadowlark.Wren.AppHost --operation publish --step publish --output-path "$work/compose" \
    > "$work/compose.log" 2>&1 || { cat "$work/compose.log"; echo "Publishing the app host to Docker Compose failed."; exit 1; }
  # Only the API's service, because the migration job has data protection settings too.
  service="$(awk '/^(  )?[^ ]/ { inside = ($0 == "  wren-api:") } inside' "$work/compose/docker-compose.yaml")"
  for setting in AllowedHosts DataProtection__Protection DataProtection__CertificatePath DataProtection__CertificatePassword; do
    if ! grep -q "^ *$setting: ." <<< "$service"; then
      cat "$work/compose/docker-compose.yaml"; echo "The published wren-api service has no $setting."; exit 1
    fi
  done
  cp "$work/AppHostProgram.cs" src/AppHost/Program.cs

  checking "that the API's image serves the client's build, but not under the API and health paths"
  # Aspire's own Dockerfile installs the client's packages from package.json alone, before the rest is copied, so it
  # cannot reach the packages from artifacts/. This Dockerfile copies everything first. The app host publishes for
  # x64, so the client is built in a stage for this machine's platform: under emulation it takes several times as long.
  cat > angular-app/check.Dockerfile <<'EOF'
FROM --platform=$BUILDPLATFORM node:24-slim AS build
WORKDIR /app
COPY . .
RUN npm ci && npm run build

FROM scratch
COPY --from=build /app/dist /app/dist
EOF
  replace_in src/AppHost/Program.cs '"dist/wren-app/browser");' \
    '"dist/wren-app/browser", new ClientOptions { PublishDockerfile = "../../angular-app/check.Dockerfile" });'
  dotnet build src/AppHost -tl:off >/dev/null
  # Publishing asks for the hosts the API answers for. Setting them here keeps the build from waiting for an answer.
  env Parameters__wren-allowed-hosts=localhost \
    src/AppHost/bin/Debug/net11.0/Meadowlark.Wren.AppHost --operation publish --step build-wren-api > "$work/image.log" 2>&1 \
    || { cat "$work/image.log"; echo "Building the API's image failed."; exit 1; }
  # Outside development, the API starts only with encrypted data protection keys, a sign-in provider, and the hosts it
  # answers for. The check reaches neither the provider nor the database.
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

  # Usage: expect_answer <path> <status> <header line>
  # Fails, showing the answer, unless it has the status and the header line.
  expect_answer() {
    local headers
    # A stopped container answers nothing, and its logs say why.
    headers="$( (curl -s -o /dev/null -D - "$site$1" || true) | tr -d '\r')"
    if ! grep -q "^HTTP/1.1 $2 " <<< "$headers" || ! grep -qiF "$3" <<< "$headers"; then
      "$runtime" logs "$container" 2>&1 | tail -n 40; echo "$1 did not answer $2 with '$3'. Its answer was:"; echo "$headers"; exit 1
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
}

check_second_slice() {
  checking "the repository's tests with a second slice"
  cd "$repository"
  dotnet test
}

check_second_page() {
  checking "the client with a second slice"
  cd "$repository/angular-app"
  npm run check
}

# The client is created from npm packages alone, so it need not wait for the repository.
start create_client create_client
dotnet new install "$template" --debug:custom-hive "$hive" >/dev/null
dotnet new meadowlark -n Wren --slice Orders --item Order -o "$repository" --debug:custom-hive "$hive" >/dev/null

cd "$repository"
# The architecture tests ask git which files it would commit.
git init --quiet --initial-branch=main
write_nuget_config

cp -R "$repository" "$image_repository"
cp -R "$repository/openapi" "$work/client/openapi"
start repository check_repository

finish create_client
checking "that the client's API types are generated"
(cd "$client" && npm run api:types)
# The image installs the client's packages itself.
mkdir "$image_repository/angular-app"
tar -C "$client" --exclude ./node_modules -cf - . | tar -C "$image_repository/angular-app" -xf -
start client check_client
start image check_image

finish repository client
mv "$client" "$repository/angular-app"
checking "a second slice, with a project file above the repository that it must leave alone"
# The SDK's own add-reference action prefers any project file at or above the output folder to the one it is given, so
# the slice template runs a command that names its hosts instead. The stray project checks that it still does.
printf '<Project />\n' > "$work/repository/Stray.proj"
scripts/add-slice.sh Invoices Invoice --debug:custom-hive "$hive"
if [ "$(cat "$work/repository/Stray.proj")" != '<Project />' ]; then
  cat "$work/repository/Stray.proj"; echo "The slice template added references to a project outside the repository."; exit 1
fi
rm "$work/repository/Stray.proj"
for call in 'builder.AddInvoices(Database);' 'api.MapInvoices();'; do
  grep -qxF "$call" src/Web.Api.Host/Program.cs || { cat src/Web.Api.Host/Program.cs; echo "The script did not add $call"; exit 1; }
done
start second_slice check_second_slice
start second_page check_second_page
finish second_slice second_page image

echo "[$SECONDS s] The templates' repository, client and slice build and pass their checks."
