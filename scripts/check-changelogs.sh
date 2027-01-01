#!/usr/bin/env bash
# Fails when a change to what a package ships does not also change CHANGELOG.md, or when Unreleased has no heading for
# that package. An "Every package" heading counts for each package, but only when the change adds or rewords an entry
# under it: the heading stays from one change to the next until a release.
# Usage: check-changelogs.sh <base>, such as origin/main; compares the commits since HEAD left <base>.
# Tests, specs, READMEs, API declarations and analyzer release tracking ship nothing a consumer runs, so they need no
# entry. A pull request labeled "no changelog" skips this check in CI.
set -euo pipefail

base="${1:?usage: check-changelogs.sh <base>}"
cd "$(dirname "$0")/.."
# shellcheck source=scripts/changelog.sh
source scripts/changelog.sh

changed="$(git diff --name-only "$base...HEAD")"

# Prints "<package ID> <path>" for each changed path that changes what a package ships.
shipped_paths() {
  local path project
  while IFS= read -r path; do
    case "$path" in
      # A package's own CHANGELOG.md is a copy of the root's, made when it is packed.
      "" | */README.md | */CHANGELOG.md | */PublicAPI.*.txt | */AnalyzerReleases.*.md | *.spec.ts | angular/projects/angular/api/*) ;;
      src/Build.Analyzers/* | src/Build.CodeFixes/*) echo "Meadowlark.Foundation.Build $path" ;;
      src/*/*)
        project="$(cut -d/ -f2 <<< "$path")"
        # A package that is no longer built has no heading of its own; its removal is an entry of the package that
        # replaces it.
        if [[ -f "src/$project/$project.csproj" ]]; then
          echo "Meadowlark.Foundation.$project $path"
        fi ;;
      angular/projects/*/*)
        echo "$(node -p 'require(require("path").resolve(process.argv[1])).name' "$(cut -d/ -f1-3 <<< "$path")/package.json") $path" ;;
    esac
  done <<< "$changed"
}
shipped="$(shipped_paths)"
headings="$(unreleased_section CHANGELOG.md | sed -n 's/^### \(.*[^[:space:]]\)[[:space:]]*$/\1/p')"

# Prints the entries' first lines under "Every package" in Unreleased, from the changelog on standard input.
every_package_entries() {
  unreleased_section /dev/stdin | awk '/^### / { inside = /^### Every package[ \t]*$/; next } inside && /^- /'
}
before="$(git show "$(git merge-base "$base" HEAD):CHANGELOG.md" | every_package_entries)"
if [[ -z "$(every_package_entries < CHANGELOG.md | grep -vxF -e "$before" || true)" ]]; then
  headings="$(grep -vxF "Every package" <<< "$headings" || true)"
fi

missing=0
for package in $(cut -d' ' -f1 <<< "$shipped" | sort -u); do
  if ! grep -qxF CHANGELOG.md <<< "$changed" || ! grep -qxF -e "$package" -e "Every package" <<< "$headings"; then
    echo "This change affects what $package ships, but CHANGELOG.md has no entry for it. Add one under '### $package' in Unreleased for:" >&2
    grep "^$package " <<< "$shipped" | cut -d' ' -f2- | sed 's/^/  /' >&2
    missing=1
  fi
done

if (( missing == 0 )); then
  echo "Every package whose shipped files changed has a changelog entry."
fi
exit "$missing"
