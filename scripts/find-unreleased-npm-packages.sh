#!/usr/bin/env bash
# Finds the npm packages under angular/projects whose version npmjs.com does not list yet.
# Usage: find-unreleased-npm-packages.sh
# Prints "directories=<paths separated by spaces>" for GitHub Actions outputs, empty when every version is released:
# what to pack, relative to angular/, which is the build in dist/ when the project is built, as a library or by its own
# build.mjs, else the project itself. Prints each package to release on stderr.
set -euo pipefail

cd "$(dirname "$0")/../angular"
# shellcheck source=scripts/registry.sh
source ../scripts/registry.sh

directories=()
for manifest in projects/*/package.json; do
  project="$(dirname "$manifest")"
  read -r name version <<< "$(node -p "const p = require('./$manifest'); p.name + ' ' + p.version")"

  if npm_has "$name" "$version"; then
    continue
  fi

  echo "$name $version is not on npmjs.com yet." >&2
  if [[ -f "$project/ng-package.json" || -f "$project/build.mjs" ]]; then
    directories+=("dist/$(basename "$project")")
  else
    directories+=("$project")
  fi
done

# The - keeps an empty list from reading as unset under set -u in bash before 4.4.
echo "directories=${directories[*]-}"
