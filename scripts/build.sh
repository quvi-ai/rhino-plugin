#!/usr/bin/env bash
# Builds QuviaiRhino.rhp and stages a Yak package folder in dist/.
# The .yak file itself is created with Rhino's yak tool (Windows/macOS):
#   cd dist/QUVIAI && yak build --platform win   # macOS: add later, after testing
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build src/QuviaiRhino/QuviaiRhino.csproj -c Release
out=src/QuviaiRhino/bin/Release/net7.0
rm -rf dist && mkdir -p dist/QUVIAI
cp "$out/QuviaiRhino.rhp" dist/QUVIAI/
cp manifest.yml dist/QUVIAI/manifest.yml
cp src/QuviaiRhino/Resources/icon.png dist/QUVIAI/icon.png
cp LICENSE dist/QUVIAI/LICENSE.txt
echo "Staged: dist/QUVIAI ($(ls dist/QUVIAI | tr '\n' ' '))"
