#!/usr/bin/env bash
# Marks each package that a release published as released, for the pull request that follows the release.
# Usage: mark-released.sh [date], the release's date as yyyy-mm-dd, today in UTC by default.
# A package counts as published when its changelog's Unreleased section has entries and nuget.org or npmjs.com lists its
# version. For each, it gives the Unreleased entries a heading of their own, "## <version> (<date>)"; for a NuGet
# package, it also moves PublicAPI.Unshipped.txt to the end of PublicAPI.Shipped.txt and sets
# PackageValidationBaselineVersion to the version; for the Build package, it moves the analyzer releases too. A package
# already marked, or not published, is left as it is, so running it twice changes nothing more. It names each package
# with Unreleased entries whose version is not listed yet, such as one nuget.org is still validating, and then fails.
set -euo pipefail

date="${1:-$(date -u +%F)}"
# a tag name such as release/2026-12-08.2 would otherwise become every changelog heading's date
if [[ ! "$date" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}$ ]] || [[ "$(date -u -j -f %F "$date" +%F 2>/dev/null || date -u -d "$date" +%F 2>/dev/null)" != "$date" ]]; then
  echo "mark-released.sh takes the release's date as yyyy-mm-dd, such as 2026-12-08, not '$date'." >&2
  exit 2
fi
cd "$(dirname "$0")/.."
# shellcheck source=scripts/registry.sh
source scripts/registry.sh
# shellcheck source=scripts/changelog.sh
source scripts/changelog.sh
# shellcheck source=scripts/packages.sh
source scripts/packages.sh

mark_changelog() {
  local changelog="$1" version="$2" marked
  marked="$(awk -v heading="## $version ($date)" '{ print } /^## Unreleased[ \t]*$/ { print ""; print heading }' "$changelog")"
  printf '%s\n' "$marked" > "$changelog"
}

# A "*REMOVED*" line in Unshipped takes its member out of Shipped, which may not hold removals; every other line is
# added to the end of Shipped.
mark_public_api() {
  local directory="$1" unshipped shipped
  unshipped="$(grep -v '^#nullable enable$' "$directory/PublicAPI.Unshipped.txt" | sed '/^$/d' || true)"
  if [[ -n "$unshipped" ]]; then
    shipped="$(awk 'NR == FNR { if (sub(/^\*REMOVED\*/, "")) removed[$0] = 1; next } !($0 in removed)' \
      <(printf '%s\n' "$unshipped") "$directory/PublicAPI.Shipped.txt")"
    { printf '%s\n' "$shipped"; printf '%s\n' "$unshipped" | grep -v '^\*REMOVED\*' || true; } > "$directory/PublicAPI.Shipped.txt"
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
waiting=0
for project in src/*/*.csproj; do
  directory="$(dirname "$project")"
  [[ -f "$directory/CHANGELOG.md" ]] && has_unreleased "$directory/CHANGELOG.md" || continue
  package="$(nuget_package "$project")"
  [[ -n "$package" ]] || continue
  read -r id version <<< "$package"
  if ! nuget_has "$id" "$version"; then
    echo "Not on nuget.org yet: $id $version."
    waiting=$((waiting + 1))
    continue
  fi

  mark_changelog "$directory/CHANGELOG.md" "$version"
  mark_public_api "$directory"
  if grep -q '<PackageValidationBaselineVersion>' "$project"; then
    sed -i.bak "s|<PackageValidationBaselineVersion>.*</PackageValidationBaselineVersion>|<PackageValidationBaselineVersion>$version</PackageValidationBaselineVersion>|" "$project"
  else
    # a package's first release: from now on it is compared with it
    sed -i.bak "s|^\( *\)<Version>\(.*\)</Version>|&\n\1<PackageValidationBaselineVersion>$version</PackageValidationBaselineVersion>|" "$project"
  fi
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
  package="$(npm_package "$manifest")"
  read -r name version <<< "$package"
  if ! npm_has "$name" "$version"; then
    echo "Not on npmjs.com yet: $name $version."
    waiting=$((waiting + 1))
    continue
  fi

  mark_changelog "$directory/CHANGELOG.md" "$version"
  echo "Marked $name $version as released."
  marked=$((marked + 1))
done

echo "Marked $marked packages as released."
if ((waiting > 0)); then
  echo "$waiting packages with Unreleased entries are not listed at their version. nuget.org lists a version a few" \
    "minutes after it is pushed: once the release's publish job has passed, run this again; it marks only what it has not." >&2
  exit 1
fi
