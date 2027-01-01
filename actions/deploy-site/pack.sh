#!/usr/bin/env bash
# Builds a site's images and packs them with its Compose file: pack.sh <site> <app host's project file> <output folder>
# It writes version.tar.gz to the folder. It needs the .NET SDK, and Docker or Podman, and none of the site's settings.
set -euo pipefail
if [[ $# -ne 3 || -z "$1" || -z "$3" || ! -f "$2" ]]; then
  echo "Usage: pack.sh <site> <app host's project file> <output folder>. The site is '${1:-}' and the project file '${2:-}'." >&2
  exit 2
fi
site="$1" project="$2"
mkdir -p "$3"
output="$(cd "$3" && pwd)"

# Started as a program, because "dotnet run" can start the Aspire CLI, which would have to be installed at the right version.
dotnet build "$project" --configuration Release
program="$(dotnet msbuild "$project" -property:Configuration=Release -getProperty:TargetPath)"
cd "$(dirname "$project")"
dotnet "$program" --operation publish --step "pack-$site" --output-path "$output" --environment production
