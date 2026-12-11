#!/usr/bin/env bash
# Prints a release's notes from CHANGELOG.md's Unreleased section, which is what the release publishes: every Upgrading
# entry first, under the package it belongs to, so a consumer sees what to change before what changed, then the section.
# Usage: write-release-notes.sh <CHANGELOG.md>
set -euo pipefail

changelog="${1:?usage: write-release-notes.sh <CHANGELOG.md>}"

# shellcheck source=scripts/changelog.sh
source "$(dirname "$0")/changelog.sh"

section="$(unreleased_section "$changelog" | sed -e '/./,$!d' | sed -e ':a' -e '/^\n*$/{$d;N;ba' -e '}')"
if [[ -z "$section" ]]; then
  echo "$changelog has nothing under Unreleased, but a release publishes it." >&2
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
