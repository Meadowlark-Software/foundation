#!/usr/bin/env bash
# Finds the npm packages under angular/projects whose version npmjs.com does not list yet.
# Usage: find-unreleased-npm-packages.sh
# Prints "directories=<paths separated by spaces>" for GitHub Actions outputs, empty when every version is released:
# what to pack, relative to angular/, which is the build in dist/ when the project is built, as a library or by its own
# build.mjs, else the project itself. Prints each package to release on stderr.
set -euo pipefail

cd "$(dirname "$0")/../angular"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT

directories=()
for manifest in projects/*/package.json; do
  project="$(dirname "$manifest")"
  name="$(node -p "require('./$manifest').name")"
  version="$(node -p "require('./$manifest').version")"

  # The registry answers 404 for a package or version it has never seen.
  status="$(curl --silent --show-error --output "$scratch/version.json" --write-out '%{http_code}' \
    "https://registry.npmjs.org/$name/$version")"
  case "$status" in
    200) continue ;;
    404) ;;
    *)
      echo "npmjs.com answered $status for $name@$version; expected 200 or 404." >&2
      exit 1
      ;;
  esac

  echo "$name $version is not on npmjs.com yet." >&2
  if [[ -f "$project/ng-package.json" || -f "$project/build.mjs" ]]; then
    directories+=("dist/$(basename "$project")")
  else
    directories+=("$project")
  fi
done

echo "directories=${directories[*]}"
