#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
sdk_dir=/workspace/.amcore-sdk
sdk_version=11.0.100
if [[ -x "$sdk_dir/dotnet" ]] && [[ "$("$sdk_dir/dotnet" --version)" = "$sdk_version" ]]; then exit 0; fi
archive=$(mktemp)
trap 'rm -f "$archive"' EXIT
curl -fLSs --retry 2 "https://builds.dotnet.microsoft.com/dotnet/Sdk/$sdk_version/dotnet-sdk-$sdk_version-linux-x64.tar.gz" -o "$archive"
printf '%s  %s\n' 1bec9cca2ec689b1e80245b84f2b53c9441d1aa6daccf2ceb27490768bffa95954fa585bd275def31069d874d543d9ba9e6591fe9ade2dbd9f34ec5c0fd0050c "$archive" | sha512sum -c -
mkdir -p "$sdk_dir"
tar -xzf "$archive" -C "$sdk_dir"
