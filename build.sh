#!/usr/bin/env bash
# Builds dist/Intuos4Companion.zip, ready to be installed in OpenTabletDriver
set -euo pipefail
cd "$(dirname "$0")"

rm -rf dist
dotnet publish src -c Release -o dist/publish
zip -j dist/Intuos4Companion.zip dist/publish/Intuos4Companion.dll metadata.json
