#!/bin/bash
# Zips the shareable builds into Builds/dist/ (nothing is uploaded). Build first:
#   tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMacUniversal
#   tools/unity.sh buildweb -quit -executeMethod AfterHour.Editor.BuildTools.BuildWebGL
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT" || exit 1
mkdir -p Builds/dist
if [ -d Builds/MacUniversal/AfterHour.app ]; then
  rm -f Builds/dist/AfterHour-mac-universal.zip
  ditto -c -k --keepParent Builds/MacUniversal/AfterHour.app Builds/dist/AfterHour-mac-universal.zip && echo "wrote Builds/dist/AfterHour-mac-universal.zip"
else echo "skip: Builds/MacUniversal/AfterHour.app missing"; fi
if [ -d Builds/WebGL ]; then
  rm -f Builds/dist/AfterHour-webgl.zip
  ditto -c -k --keepParent Builds/WebGL Builds/dist/AfterHour-webgl.zip && echo "wrote Builds/dist/AfterHour-webgl.zip"
else echo "skip: Builds/WebGL missing"; fi
ls -lh Builds/dist
