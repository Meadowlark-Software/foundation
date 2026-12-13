# shellcheck shell=bash
# Reads a package's ID and version from the file that sets them. Sourced by the release scripts.
# Each function fails when the file cannot be read, so call it in an assignment of its own, where set -e sees that.

# Usage: nuget_package <csproj>
# Prints "<id> <version>" for a packable project, and nothing for a project that does not pack, such as an analyzer the
# Build package carries.
nuget_package() {
  local properties
  properties="$(dotnet msbuild "$1" -getProperty:IsPackable -getProperty:PackageId -getProperty:Version)" || return
  jq -r 'select(.Properties.IsPackable == "true") | "\(.Properties.PackageId) \(.Properties.Version)"' <<< "$properties"
}

# Usage: npm_package <package.json>
# Prints "<name> <version>".
npm_package() {
  node -p 'const p = require(require("path").resolve(process.argv[1])); `${p.name} ${p.version}`' "$1"
}
