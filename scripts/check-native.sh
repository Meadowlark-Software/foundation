#!/usr/bin/env bash
# Checks that an app can use Meadowlark.Foundation.Web and Meadowlark.Foundation.Web.SignIn with native AOT: runs
# test/Web.SignIn.Native, which checks its own answers, first on the .NET runtime and then published with native AOT. A
# trimming or AOT warning, in these packages or one they use, fails the publish.
# It needs the platform's C toolchain: clang and zlib1g-dev on Ubuntu, or Xcode's command-line tools on macOS.
# Usage: scripts/check-native.sh
set -euo pipefail

cd "$(dirname "$0")/.."
project=test/Web.SignIn.Native
output="$(mktemp -d)"
trap 'rm -rf "$output"' EXIT

echo "On the .NET runtime:"
dotnet run --project "$project" --configuration Release

echo "With native AOT:"
dotnet publish "$project" --configuration Release --use-current-runtime --output "$output"
# A native program has no assembly beside it, so this is not the .NET runtime again.
if [[ -e "$output/Meadowlark.Foundation.Web.SignIn.Native.dll" ]]; then
  echo "The publish did not use native AOT." >&2
  exit 1
fi
"$output/Meadowlark.Foundation.Web.SignIn.Native"
