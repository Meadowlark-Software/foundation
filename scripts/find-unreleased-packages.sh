#!/usr/bin/env bash
# Finds the packable projects under src whose version nuget.org does not list yet.
# Usage: find-unreleased-packages.sh
# Prints "projects=<paths separated by spaces>" for GitHub Actions outputs, empty when every version is released, and
# each package to release on stderr.
set -euo pipefail

cd "$(dirname "$0")/.."
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT

projects=()
for project in src/*/*.csproj; do
  properties="$(dotnet msbuild "$project" -getProperty:IsPackable -getProperty:PackageId -getProperty:Version)"
  if [[ "$(jq -r .Properties.IsPackable <<< "$properties")" != "true" ]]; then
    continue
  fi
  id="$(jq -r .Properties.PackageId <<< "$properties")"
  version="$(jq -r .Properties.Version <<< "$properties")"

  # nuget.org's flat container lists every version of an ID, normalized to lower case, and answers 404 for an ID it
  # has never seen.
  lower_id="$(tr '[:upper:]' '[:lower:]' <<< "$id")"
  status="$(curl --silent --show-error --output "$scratch/index.json" --write-out '%{http_code}' \
    "https://api.nuget.org/v3-flatcontainer/$lower_id/index.json")"
  case "$status" in
    200) released="$(jq -r --arg v "$(tr '[:upper:]' '[:lower:]' <<< "$version")" '.versions | index($v) != null' "$scratch/index.json")" ;;
    404) released=false ;;
    *)
      echo "nuget.org answered $status for $id; expected 200 or 404." >&2
      exit 1
      ;;
  esac

  if [[ "$released" == "false" ]]; then
    echo "$id $version is not on nuget.org yet." >&2
    projects+=("$project")
  fi
done

echo "projects=${projects[*]}"
