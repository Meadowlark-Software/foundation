#!/usr/bin/env bash
# Finds the npm package under angular/projects whose name a release tag gives, and checks the tag's version against it.
# Usage: find-tagged-npm-package.sh <name>/v<Version>, such as @meadowlark-software/angular/v0.1.0
# Prints "directory=<path>", what to pack relative to angular/, for GitHub Actions outputs: the build in dist/ when the
# project is built, as a library or by its own build.mjs, else the project itself.
set -euo pipefail

tag="${1:?usage: find-tagged-npm-package.sh <name>/v<Version>}"
if [[ "$tag" != @*/*/v* ]]; then
  echo "Tag '$tag' is not @<scope>/<name>/v<Version>." >&2
  exit 1
fi
name="${tag%/v*}"
version="${tag##*/v}"

cd "$(dirname "$0")/../angular"
project=""
for manifest in projects/*/package.json; do
  if [[ "$(node -p "require('./$manifest').name")" == "$name" ]]; then
    project="$(dirname "$manifest")"
  fi
done
if [[ -z "$project" ]]; then
  echo "No project under angular/projects is named '$name'." >&2
  exit 1
fi

actual="$(node -p "require('./$project/package.json').version")"
if [[ "$actual" != "$version" ]]; then
  echo "Tag '$tag' says version $version, but $project has version $actual." >&2
  exit 1
fi

if [[ -f "$project/ng-package.json" || -f "$project/build.mjs" ]]; then
  echo "directory=dist/$(basename "$project")"
else
  echo "directory=$project"
fi
