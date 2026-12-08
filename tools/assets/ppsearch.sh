#!/bin/bash
# usage: ppsearch.sh "query" -> lists models: id | title | author | licence | animated | glb
q=$(python3 -c "import urllib.parse,sys;print(urllib.parse.quote(sys.argv[1]))" "$1")
curl -sL -A "Mozilla/5.0" "https://poly.pizza/search/$q" | grep -oE '"/m/[A-Za-z0-9_-]+"' | tr -d '"' | sort -u | head -${2:-15} | while read m; do
  curl -sL -A "Mozilla/5.0" "https://poly.pizza$m" -o ${TMPDIR:-/tmp}/ah_m.html
  t=$(grep -oE 'property="og:title" content="[^"]*' ${TMPDIR:-/tmp}/ah_m.html | sed 's/.*content="//' | head -1)
  lic=$(grep -oiE 'CC0|Creative Commons Attribution' ${TMPDIR:-/tmp}/ah_m.html | head -1)
  an=$(grep -oiE '>Animated<' ${TMPDIR:-/tmp}/ah_m.html | head -1)
  glb=$(grep -oE 'https://static\.poly\.pizza/[A-Za-z0-9_./-]+\.glb' ${TMPDIR:-/tmp}/ah_m.html | head -1)
  echo "${m#/m/} | $t | $lic | $an | $glb"
done
