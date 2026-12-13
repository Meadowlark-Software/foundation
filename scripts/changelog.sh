# shellcheck shell=bash
# Reads the repository's CHANGELOG.md. Sourced by the release scripts.

# Usage: unreleased_section <CHANGELOG.md>
# Prints the lines between "## Unreleased" and the next "## " heading.
unreleased_section() {
  awk '/^## Unreleased[ \t]*$/ { inside = 1; next } /^## / { inside = 0 } inside' "$1"
}

# Usage: has_unreleased <CHANGELOG.md>
# Not grep -q: it stops reading at the first match, and under pipefail awk's broken pipe would then fail the check.
has_unreleased() {
  unreleased_section "$1" | grep '[^[:space:]]' > /dev/null
}
