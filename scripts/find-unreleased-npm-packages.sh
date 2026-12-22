#!/usr/bin/env bash
# Finds the npm packages under angular/projects whose version npmjs.com does not list yet.
# Usage: find-unreleased-npm-packages.sh
# Prints a GitHub Actions output named "packages", with a line "<project> <name> <version> <tarball>" for each package
# to release. It is empty when every version is released. <project> is relative to angular/, and <tarball> is the file
# name npm pack gives the package. Also prints each package to release on stderr.
set -euo pipefail

cd "$(dirname "$0")/../angular"
# shellcheck source=scripts/registry.sh
source ../scripts/registry.sh
# shellcheck source=scripts/packages.sh
source ../scripts/packages.sh

echo "packages<<END_OF_PACKAGES"
for manifest in projects/*/package.json; do
  project="$(dirname "$manifest")"
  package="$(npm_package "$manifest")"
  read -r name version <<< "$package"

  if npm_has "$name" "$version"; then
    continue
  fi

  echo "$name $version is not on npmjs.com yet." >&2
  # npm pack names @scope/name's tarball scope-name-<version>.tgz.
  tarball="${name#@}"
  echo "$project $name $version ${tarball//\//-}-$version.tgz"
done
echo "END_OF_PACKAGES"
