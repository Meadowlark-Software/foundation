#!/usr/bin/env bash
# Prints a release's notes from the parts write-package-notes.sh wrote: every Upgrading entry first, under the package
# it belongs to, so a consumer sees what to change before what changed, then each package's part.
# Usage: write-release-notes.sh <part.md>...
set -euo pipefail

if (( $# == 0 )); then
  echo "usage: write-release-notes.sh <part.md>..." >&2
  exit 1
fi

for part in "$@"; do
  if [[ "$(head -n 1 "$part")" != "## "* ]]; then
    echo "$part does not start with a '## <name> <version>' heading, so write-package-notes.sh did not write it." >&2
    exit 1
  fi
done

upgrading="$(for part in "$@"; do
  awk '
    NR == 1 { package = substr($0, 4); next }
    /^- \*\*Upgrading\*\*/ { if (!named) { print "**" package "**\n"; named = 1 } entry = 1; print; next }
    /^- / { entry = 0 }
    /^  / && entry { print }
    END { if (named) print "" }
  ' "$part"
done)"

if [[ -n "$upgrading" ]]; then
  printf '# Upgrading\n\n%s\n\n# Packages\n\n' "$upgrading"
fi
for part in "$@"; do
  cat "$part"
  echo
done
