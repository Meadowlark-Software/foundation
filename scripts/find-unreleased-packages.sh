#!/usr/bin/env bash
# Finds the packable projects under src whose version nuget.org does not list yet.
# Usage: find-unreleased-packages.sh
# Prints "projects=<paths separated by spaces>" for GitHub Actions outputs, empty when every version is released, and
# each package to release on stderr.
set -euo pipefail

cd "$(dirname "$0")/.."
# shellcheck source=scripts/registry.sh
source scripts/registry.sh

projects=()
for project in src/*/*.csproj; do
  properties="$(dotnet msbuild "$project" -getProperty:IsPackable -getProperty:PackageId -getProperty:Version)"
  if [[ "$(jq -r .Properties.IsPackable <<< "$properties")" != "true" ]]; then
    continue
  fi
  id="$(jq -r .Properties.PackageId <<< "$properties")"
  version="$(jq -r .Properties.Version <<< "$properties")"

  if ! nuget_has "$id" "$version"; then
    echo "$id $version is not on nuget.org yet." >&2
    projects+=("$project")
  fi
done

# The - keeps an empty list from reading as unset under set -u in bash before 4.4.
echo "projects=${projects[*]-}"
