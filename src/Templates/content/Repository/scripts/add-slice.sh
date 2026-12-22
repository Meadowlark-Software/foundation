#!/usr/bin/env bash
# Adds a slice: its projects, its calls in the hosts' Program.cs, its endpoints in the API's document, and its page in the
# client.
# Usage: scripts/add-slice.sh <Slices> <Slice> [<dotnet new argument>...], such as scripts/add-slice.sh Invoices Invoice.
# It needs the templates: dotnet new install Meadowlark.Foundation.Templates.
set -euo pipefail

if [[ $# -lt 2 ]]; then
  echo "usage: $0 <Slices> <Slice> [<dotnet new argument>...], such as $0 Invoices Invoice" >&2
  exit 2
fi

slices="$1"
item="$2"
shift 2
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

api=src/Web.Api.Host/Program.cs
migrations=src/Persistence.Migrations.Host/Program.cs
usings='^using Meadowlark[.]Starling[.]'
services='^builder[.]Add[A-Za-z0-9]+[(]Database[)];'
endpoints='^(var api = |api[.]Map[A-Za-z0-9]+[(][)];)'
contexts='^ +builder[.]Add[A-Za-z0-9]+Migration[(]Database[)];'

if [[ -e "src/$slices" ]]; then
  echo "src/$slices already exists." >&2
  exit 1
fi

# Checked before anything is changed, so a Program.cs this script cannot edit leaves the repository as it was.
require_line() {
  if ! grep -Eq "$2" "$1"; then
    echo "$1 has no line that matches $2, so this script cannot add the slice there. Follow 'A new slice' in README.md." >&2
    exit 1
  fi
}
require_line "$api" "$usings"
require_line "$api" "$services"
require_line "$api" "$endpoints"
require_line "$migrations" "$usings"
require_line "$migrations" "$contexts"

# Usage: insert_after_last <file> <pattern> <line>
insert_after_last() {
  local edited
  edited="$(awk -v pattern="$2" -v line="$3" \
    'NR == FNR { if ($0 ~ pattern) last = FNR; next } { print } FNR == last { print line }' "$1" "$1")"
  printf '%s\n' "$edited" > "$1"
}

# Its output lists steps that this script takes, so it is shown only when it fails.
if ! log="$(dotnet new meadowlark-slice -n "$slices" --item "$item" --product Starling --allow-scripts yes "$@" 2>&1)"; then
  echo "$log" >&2
  exit 1
fi

insert_after_last "$api" "$usings" "using Meadowlark.Starling.$slices.Persistence.DependencyInjection;"
insert_after_last "$api" "$usings" "using Meadowlark.Starling.$slices.WebApi;"
insert_after_last "$api" "$services" "builder.Add$slices(Database);"
insert_after_last "$api" "$endpoints" "api.Map$slices();"
insert_after_last "$migrations" "$usings" "using Meadowlark.Starling.$slices.Persistence.DependencyInjection;"
insert_after_last "$migrations" "$contexts" "        builder.Add${slices}Migration(Database);"

scripts/update-api.sh

if [[ -f angular-app/package.json ]]; then
  (cd angular-app && npx ng generate slice --slice "$slices" --item "$item")
fi

echo "Added $slices. Run dotnet test, and npm run check in angular-app/, then commit what changed."
