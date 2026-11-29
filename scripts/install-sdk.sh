#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
sdk_dir=/workspace/.amcore-sdk
sdk_version=10.0.404
if [[ -x "$sdk_dir/dotnet" ]] && [[ "$("$sdk_dir/dotnet" --version)" = "$sdk_version" ]]; then exit 0; fi
archive=$(mktemp)
trap 'rm -f "$archive"' EXIT
curl -fLSs --retry 2 "https://builds.dotnet.microsoft.com/dotnet/Sdk/$sdk_version/dotnet-sdk-$sdk_version-linux-x64.tar.gz" -o "$archive"
printf '%s  %s\n' 577d0eb17fec33d029104c5c63a1ab0accc3e28776274abef2218dbac5af18d2109b5406d26b31d76f5c245215e3ba0926a94c20246c672c41847c9e1eb1dc50 "$archive" | sha512sum -c -
mkdir -p "$sdk_dir"
tar -xzf "$archive" -C "$sdk_dir"
