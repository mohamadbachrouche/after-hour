#!/bin/bash
# Builds the game into Builds/. Usage: tools/build.sh mac|mac-universal|windows|web   (then tools/package.sh makes the zips)
# The matching build module must be installed in Unity Hub (Installs > Add modules).
case "$1" in
  mac)           METHOD=BuildMac;          TARGET=OSXUniversal ;;
  mac-universal) METHOD=BuildMacUniversal; TARGET=OSXUniversal ;;
  windows)       METHOD=BuildWindows;      TARGET=Win64 ;;
  web)           METHOD=BuildWebGL;        TARGET=WebGL ;;
  *) echo "usage: tools/build.sh mac|mac-universal|windows|web"; exit 1 ;;
esac
"$(dirname "$0")/unity.sh" "build-$1" -quit -buildTarget "$TARGET" -executeMethod "AfterHour.Editor.BuildTools.$METHOD"
