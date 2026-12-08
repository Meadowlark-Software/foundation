#!/usr/bin/env bash
# Fails when a change to what a package ships does not also change that package's CHANGELOG.md.
# Usage: check-changelogs.sh <base>, such as origin/main; compares the commits since HEAD left <base>.
# Tests, specs, READMEs, API declarations and analyzer release tracking ship nothing a consumer runs, so they need no
# entry. A pull request labeled "no changelog" skips this check in CI.
set -euo pipefail

base="${1:?usage: check-changelogs.sh <base>}"
cd "$(dirname "$0")/.."

changed="$(git diff --name-only "$base...HEAD")"

# Prints "<package> <path>" for each changed path that changes what a package ships.
shipped_paths() {
  local path
  while IFS= read -r path; do
    case "$path" in
      "" | */README.md | */CHANGELOG.md | */PublicAPI.*.txt | */AnalyzerReleases.*.md | *.spec.ts | angular/projects/angular/api/*) ;;
      src/Build.Analyzers/* | src/Build.CodeFixes/*) echo "src/Build $path" ;;
      src/*/*) echo "$(cut -d/ -f1-2 <<< "$path") $path" ;;
      angular/projects/*/*) echo "$(cut -d/ -f1-3 <<< "$path") $path" ;;
    esac
  done <<< "$changed"
}
shipped="$(shipped_paths)"

missing=0
for package in $(cut -d' ' -f1 <<< "$shipped" | sort -u); do
  if ! grep -qxF "$package/CHANGELOG.md" <<< "$changed"; then
    echo "$package changes what it ships, but not $package/CHANGELOG.md. Add an entry under Unreleased for:" >&2
    grep "^$package " <<< "$shipped" | cut -d' ' -f2- | sed 's/^/  /' >&2
    missing=1
  fi
done

if (( missing == 0 )); then
  echo "Every package whose shipped files changed has a changelog entry."
fi
exit "$missing"
