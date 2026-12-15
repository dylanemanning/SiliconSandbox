#!/usr/bin/env bash
# Packages the Windows and macOS game builds from a CI run's artifacts as the
# downloads attached to a GitHub release.
#
# Usage: package_release_builds.sh ARTIFACTS_DIR TAG OUTPUT_DIR
#   ARTIFACTS_DIR  folder holding the SiliconSandbox-<run>-Windows and
#                  SiliconSandbox-<run>-macOS artifacts, one subfolder each
#   TAG            release tag, used in the file names (for example v1.0.0)
#   OUTPUT_DIR     where SiliconSandbox-<TAG>-Windows.zip and
#                  SiliconSandbox-<TAG>-macOS.tar.gz are written
set -euo pipefail

if [ $# -ne 3 ]; then
  echo "Usage: $0 ARTIFACTS_DIR TAG OUTPUT_DIR" >&2
  exit 2
fi
artifacts=$1
tag=$2
mkdir -p "$3"
out=$(cd "$3" && pwd)
if [ ! -d "$artifacts" ]; then
  echo "::error::Artifacts folder $artifacts does not exist."
  exit 1
fi

windows=$(find "$artifacts" -type d -path '*-Windows/StandaloneWindows64' | head -n 1)
mac=$(find "$artifacts" -type f -path '*-macOS/SiliconSandbox-macOS.tar.gz' | head -n 1)
if [ -z "$windows" ] || [ ! -f "$windows/Game.exe" ]; then
  echo "::error::No Windows build (StandaloneWindows64/Game.exe) found in $artifacts."
  exit 1
fi
if [ -z "$mac" ]; then
  echo "::error::No macOS build (SiliconSandbox-macOS.tar.gz) found in $artifacts."
  exit 1
fi
if ! tar -tzf "$mac" | grep -q '^Game.app/Contents/MacOS/'; then
  echo "::error::$mac does not contain Game.app."
  exit 1
fi

# Windows: one zip that extracts to a single folder holding Game.exe.
name="SiliconSandbox-$tag-Windows"
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
mkdir "$stage/$name"
cp -R "$windows/." "$stage/$name/"
# Unity's Burst debug symbols are for diagnosing crashes, not for players
# (Unity names the folder "..._DoNotShip").
rm -rf "$stage/$name"/*_DoNotShip
rm -f "$out/$name.zip"
(cd "$stage" && zip -qr "$out/$name.zip" "$name")

# macOS: the build job already tars Game.app so its executable keeps its
# permissions; only the name changes.
cp "$mac" "$out/SiliconSandbox-$tag-macOS.tar.gz"

ls -l "$out"
