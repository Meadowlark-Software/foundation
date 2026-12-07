#!/usr/bin/env bash
# Prints one package's part of a release's notes: a heading with its name and version, then its changelog's Unreleased
# section, which is what the release publishes.
# Usage: write-package-notes.sh <name> <version> <CHANGELOG.md>
set -euo pipefail

name="${1:?usage: write-package-notes.sh <name> <version> <CHANGELOG.md>}"
version="${2:?usage: write-package-notes.sh <name> <version> <CHANGELOG.md>}"
changelog="${3:?usage: write-package-notes.sh <name> <version> <CHANGELOG.md>}"

# shellcheck source=scripts/changelog.sh
source "$(dirname "$0")/changelog.sh"

section="$(unreleased_section "$changelog" | sed -e '/./,$!d' | sed -e ':a' -e '/^\n*$/{$d;N;ba' -e '}')"
if [[ -z "$section" ]]; then
  echo "$changelog has nothing under Unreleased, but $name $version is being released." >&2
  exit 1
fi

printf '## %s %s\n\n%s\n' "$name" "$version" "$section"
