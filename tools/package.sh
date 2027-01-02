#!/bin/bash
# Zips the shareable builds into Builds/dist/ (nothing is uploaded). Build first: tools/build.sh mac-universal|windows|web
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT" || exit 1
mkdir -p Builds/dist
# pack <folder in Builds> <zip name>: the zip contains the folder itself
pack() {
  if [ ! -e "Builds/$1" ]; then echo "skip: Builds/$1 missing"; return; fi
  rm -f "Builds/dist/${2:?}"
  if command -v ditto >/dev/null; then ditto -c -k --keepParent "Builds/$1" "Builds/dist/$2"
  elif [[ "$1" = *.app ]]; then echo "skip: Builds/$1 can only be zipped on a Mac (other systems lose the start permission)"; return
  else . tools/python.sh; "$PYTHON" -m zipfile -c "Builds/dist/$2" "Builds/$1"; fi && echo "wrote Builds/dist/$2"
}
pack MacUniversal/AfterHour.app AfterHour-mac-universal.zip
pack Windows AfterHour-windows.zip
pack WebGL AfterHour-webgl.zip
ls -lh Builds/dist
