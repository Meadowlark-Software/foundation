#!/usr/bin/env bash
# Prints a release's notes from CHANGELOG.md's Unreleased section: every Upgrading entry first, under its package's
# name, so a consumer sees what to change before what changed, and then the whole section.
# Usage: write-release-notes.sh <CHANGELOG.md>
set -euo pipefail

changelog="${1:?usage: write-release-notes.sh <CHANGELOG.md>}"

# shellcheck source=scripts/changelog.sh
source "$(dirname "$0")/changelog.sh"

section="$(unreleased_section "$changelog" | sed -e '/./,$!d' | sed -e ':a' -e '/^\n*$/{$d;N;ba' -e '}')"
if [[ -z "$section" ]]; then
  echo "$changelog has nothing under Unreleased. Add the release's entries there." >&2
  exit 1
fi

upgrading="$(awk '
  /^### / { package = substr($0, 5); named = 0; entry = 0; next }
  /^- \*\*Upgrading\*\*/ { if (!named) { if (printed) print ""; print "**" package "**\n"; named = 1; printed = 1 } entry = 1; print; next }
  /^- / { entry = 0 }
  /^  / && entry { print }
' <<< "$section")"

if [[ -n "$upgrading" ]]; then
  printf '## Upgrading\n\n%s\n\n## Packages\n\n' "$upgrading"
fi
printf '%s\n' "$section"
