#!/usr/bin/env bash
# Rebuilds the API, commits its OpenAPI document to openapi/ and regenerates the client's types from it. Run it after
# changing an endpoint, and commit what it changes with the change.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

dotnet build src/Web.Api.Host/Web.Api.Host.csproj
cp src/Web.Api.Host/obj/starling-api.json openapi/starling-api.json

if [[ -f angular-app/package.json ]]; then
  (cd angular-app && npm run api:types)
fi
