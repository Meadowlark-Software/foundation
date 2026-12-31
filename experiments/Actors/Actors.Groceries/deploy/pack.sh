#!/usr/bin/env bash
# Packs the app as it is here into one file to deploy on a server, as the README says: pack.sh <version.tar.gz>
# It holds docker-compose.yaml; images.tar, with the app's image; and images.env, which names that image. It holds no setting or secret.
set -euo pipefail
if [[ $# -ne 1 ]]; then
  echo "Usage: pack.sh <version.tar.gz>" >&2
  exit 2
fi
mkdir -p "$(dirname "$1")"
output="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# A name of its own for each version, so that the server can tell them apart.
tag="$(date -u +%Y%m%d%H%M%S)"
cd "$(dirname "$0")/../../Actors.Groceries.AppHost"
dotnet run -- --operation publish --step publish --output-path "$work/compose" > "$work/log" 2>&1 || { cat "$work/log" >&2; exit 1; }

# Not native, as a Mac cannot make a native program for Linux. The server's processor is x64, whatever this computer's is.
dotnet publish ../Actors.Groceries --os linux --arch x64 -t:PublishContainer -p:PublishAot=false \
  -p:ContainerImageTag="$tag" -p:ContainerArchiveOutputPath="$work/images.tar" > "$work/log" 2>&1 || { cat "$work/log" >&2; exit 1; }

echo "GROCERIES_APP_IMAGE=groceries-app:$tag" > "$work/images.env"
cp "$work/compose/docker-compose.yaml" "$work/"
COPYFILE_DISABLE=1 tar --no-xattrs -czf "$output" -C "$work" docker-compose.yaml images.env images.tar
echo "Packed groceries-app:$tag into $output."
