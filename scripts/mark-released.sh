#!/usr/bin/env bash
# Marks each package that a release published as released, for the pull request that follows the release.
# Usage: mark-released.sh [date], the release's date as yyyy-mm-dd, today in UTC by default.
# A package counts as published when its changelog's Unreleased section has entries and nuget.org or npmjs.com lists its
# version. For each, it gives the Unreleased entries a heading of their own, "## <version> (<date>)"; for a NuGet
# package, it also moves PublicAPI.Unshipped.txt to the end of PublicAPI.Shipped.txt and sets
# PackageValidationBaselineVersion to the version; for the Build package, it moves the analyzer releases too. A package
# already marked, or not published, is left as it is, so running it twice changes nothing more.
set -euo pipefail

date="${1:-$(date -u +%F)}"
cd "$(dirname "$0")/.."
# shellcheck source=scripts/registry.sh
source scripts/registry.sh
# shellcheck source=scripts/changelog.sh
source scripts/changelog.sh

mark_changelog() {
  local changelog="$1" version="$2" marked
  marked="$(awk -v heading="## $version ($date)" '{ print } /^## Unreleased[ \t]*$/ { print ""; print heading }' "$changelog")"
  printf '%s\n' "$marked" > "$changelog"
}

mark_public_api() {
  local directory="$1" unshipped
  unshipped="$(grep -v '^#nullable enable$' "$directory/PublicAPI.Unshipped.txt" | sed '/^$/d' || true)"
  if [[ -n "$unshipped" ]]; then
    printf '%s\n' "$unshipped" >> "$directory/PublicAPI.Shipped.txt"
    printf '#nullable enable\n' > "$directory/PublicAPI.Unshipped.txt"
  fi
}

mark_analyzer_releases() {
  local version="$1" directory=src/Build.Analyzers rules
  rules="$(grep -v '^;' "$directory/AnalyzerReleases.Unshipped.md" | sed -e '/./,$!d' || true)"
  if [[ -n "$rules" ]]; then
    printf '\n## Release %s\n\n%s\n' "$version" "$rules" >> "$directory/AnalyzerReleases.Shipped.md"
    grep '^;' "$directory/AnalyzerReleases.Unshipped.md" > "$directory/AnalyzerReleases.Unshipped.md.new"
    mv "$directory/AnalyzerReleases.Unshipped.md.new" "$directory/AnalyzerReleases.Unshipped.md"
  fi
}

marked=0
for project in src/*/*.csproj; do
  directory="$(dirname "$project")"
  [[ -f "$directory/CHANGELOG.md" ]] && has_unreleased "$directory/CHANGELOG.md" || continue
  properties="$(dotnet msbuild "$project" -getProperty:PackageId -getProperty:Version)"
  id="$(jq -r .Properties.PackageId <<< "$properties")"
  version="$(jq -r .Properties.Version <<< "$properties")"
  nuget_has "$id" "$version" || continue

  mark_changelog "$directory/CHANGELOG.md" "$version"
  mark_public_api "$directory"
  sed -i.bak "s|<PackageValidationBaselineVersion>.*</PackageValidationBaselineVersion>|<PackageValidationBaselineVersion>$version</PackageValidationBaselineVersion>|" "$project"
  rm "$project.bak"
  if [[ "$directory" == src/Build ]]; then
    mark_analyzer_releases "$version"
  fi
  echo "Marked $id $version as released."
  marked=$((marked + 1))
done

for manifest in angular/projects/*/package.json; do
  directory="$(dirname "$manifest")"
  [[ -f "$directory/CHANGELOG.md" ]] && has_unreleased "$directory/CHANGELOG.md" || continue
  read -r name version <<< "$(node -p "const p = require('./$manifest'); p.name + ' ' + p.version")"
  npm_has "$name" "$version" || continue

  mark_changelog "$directory/CHANGELOG.md" "$version"
  echo "Marked $name $version as released."
  marked=$((marked + 1))
done

echo "Marked $marked packages as released."
