#!/usr/bin/env bash
# Finds the packable projects under src whose version nuget.org does not list yet.
# Usage: find-unreleased-packages.sh
# Prints a GitHub Actions output named "packages", with a line "<project> <id> <version>" for each package to release.
# It is empty when every version is released. Also prints each package to release on stderr.
set -euo pipefail

cd "$(dirname "$0")/.."
# shellcheck source=scripts/registry.sh
source scripts/registry.sh
# shellcheck source=scripts/packages.sh
source scripts/packages.sh

echo "packages<<END_OF_PACKAGES"
for project in src/*/*.csproj; do
  package="$(nuget_package "$project")"
  [[ -n "$package" ]] || continue
  read -r id version <<< "$package"

  if ! nuget_has "$id" "$version"; then
    echo "$id $version is not on nuget.org yet." >&2
    echo "$project $id $version"
  fi
done
echo "END_OF_PACKAGES"
