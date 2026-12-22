#!/usr/bin/env bash
# Marks the shared version as released, for the pull request that follows the release.
# Usage: mark-released.sh [date], the release's date as yyyy-mm-dd; the default is today in UTC.
# Once nuget.org and npmjs.com list every package at the version, it:
# - moves CHANGELOG.md's Unreleased entries under a heading of their own, "## <version> (<date>)";
# - moves each package's PublicAPI.Unshipped.txt to the end of its PublicAPI.Shipped.txt;
# - moves the Build package's analyzer releases to their shipped file;
# - sets PackageValidationBaselineVersion in Directory.Build.props to the version.
# If a package is not listed yet, such as one nuget.org is still validating, it changes nothing, names each such
# package, and fails. It also changes nothing for a version already marked.
set -euo pipefail

date="${1:-$(date -u +%F)}"
# Without this check, a tag name such as release/2026-12-08.2 would become the changelog heading's date.
if [[ ! "$date" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}$ ]] || [[ "$(date -u -j -f %F "$date" +%F 2>/dev/null || date -u -d "$date" +%F 2>/dev/null)" != "$date" ]]; then
  echo "'$date' is not a date in the form yyyy-mm-dd. Pass the release's date, such as 2026-12-08." >&2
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

version="$(sed -n 's|^ *<Version>\(.*\)</Version> *$|\1|p' Directory.Build.props)"
if grep -q "^## $version " CHANGELOG.md; then
  echo "$version is already marked as released."
  exit 0
fi
if ! has_unreleased CHANGELOG.md; then
  echo "CHANGELOG.md has nothing under Unreleased, so $version was not released." >&2
  exit 1
fi

waiting=0
for project in src/*/*.csproj; do
  package="$(nuget_package "$project")"
  [[ -n "$package" ]] || continue
  read -r id _ <<< "$package"
  if ! nuget_has "$id" "$version"; then
    echo "Not on nuget.org yet: $id $version."
    waiting=$((waiting + 1))
  fi
done
for manifest in angular/projects/*/package.json; do
  read -r name _ <<< "$(npm_package "$manifest")"
  if ! npm_has "$name" "$version"; then
    echo "Not on npmjs.com yet: $name $version."
    waiting=$((waiting + 1))
  fi
done
if ((waiting > 0)); then
  echo "$waiting packages are not listed at $version. nuget.org lists a version a few minutes after it is pushed." \
    "Run this again after the release's publish job passes." >&2
  exit 1
fi

mark_changelog CHANGELOG.md "$version"
for unshipped in src/*/PublicAPI.Unshipped.txt; do
  mark_public_api "$(dirname "$unshipped")"
done
mark_analyzer_releases "$version"
for project in src/*/*.csproj; do
  sed -i.bak '/<PackageValidationBaselineVersion>/d' "$project"
  rm "$project.bak"
done
if grep -q '<PackageValidationBaselineVersion>' Directory.Build.props; then
  sed -i.bak "s|<PackageValidationBaselineVersion>.*</PackageValidationBaselineVersion>|<PackageValidationBaselineVersion>$version</PackageValidationBaselineVersion>|" Directory.Build.props
else
  # This is the first release at the shared version, which every package is compared with from now on.
  sed -i.bak "s|^\( *\)<Version>\(.*\)</Version>|&\n\1<PackageValidationBaselineVersion>$version</PackageValidationBaselineVersion>|" Directory.Build.props
fi
rm Directory.Build.props.bak
echo "Marked $version as released."
