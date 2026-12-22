#!/usr/bin/env bash
# Adds an EF migration to a slice's context, or to HostContext when <Slice> is Host.
# Usage: scripts/add-migration.sh <Slice> <MigrationName>, such as scripts/add-migration.sh Notes AddNoteTags.
# The migration host is the startup project, so dotnet ef reads the context as the migration job registers it.
set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "usage: $0 <Slice> <MigrationName>" >&2
  exit 2
fi

slice="$1"
name="$2"
root="$(cd "$(dirname "$0")/.." && pwd)"

cd "$root"
dotnet tool restore >/dev/null
dotnet ef migrations add "$name" \
  --project "src/$slice.Persistence/$slice.Persistence.csproj" \
  --startup-project src/Persistence.Migrations.Host/Persistence.Migrations.Host.csproj \
  --context "${slice}Context" \
  --output-dir Migrations
