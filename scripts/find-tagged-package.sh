#!/usr/bin/env bash
# Finds the project under src whose package a release tag names, and checks the tag's version against it.
# Usage: find-tagged-package.sh <PackageId>/v<Version>
# Prints "project=<path>" for GitHub Actions outputs.
set -euo pipefail

tag="${1:?usage: find-tagged-package.sh <PackageId>/v<Version>}"
if [[ "$tag" != */v* ]]; then
  echo "Tag '$tag' is not <PackageId>/v<Version>." >&2
  exit 1
fi
id="${tag%/v*}"
version="${tag##*/v}"

project=""
for candidate in src/*/*.csproj; do
  if [[ "$(dotnet msbuild "$candidate" -getProperty:PackageId)" == "$id" ]]; then
    project="$candidate"
  fi
done
if [[ -z "$project" ]]; then
  echo "No project under src has package ID '$id'." >&2
  exit 1
fi

actual="$(dotnet msbuild "$project" -getProperty:Version)"
if [[ "$actual" != "$version" ]]; then
  echo "Tag '$tag' says version $version, but $project has version $actual." >&2
  exit 1
fi

echo "project=$project"
