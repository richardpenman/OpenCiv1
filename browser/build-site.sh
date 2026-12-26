#!/bin/bash
# build-site.sh ART_DIR OUT_DIR [Debug|Release]
# Builds the browser version and puts a complete static site in OUT_DIR: the page, .NET and the game,
# and the replacement artwork (the *.png files of ART_DIR, which must not contain original game files).
set -euo pipefail
ART=${1:?art folder}; OUT=${2:?output folder}; CONFIG=${3:-Release}
HERE=$(cd "$(dirname "$0")" && pwd)
export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet}
DOTNET=${DOTNET:-$DOTNET_ROOT/dotnet}

mkdir -p "$HERE/bin"
if [ "$CONFIG" = Release ]; then
	rm -rf "$HERE/bin/site-publish" # (files of an earlier build stay there otherwise)
	"$DOTNET" publish "$HERE/OpenCiv1.Browser.csproj" -c Release --disable-build-servers -o "$HERE/bin/site-publish" ${PUBLISH_PROPS:-} > "$HERE/bin/build-site.log"
	BUILT="$HERE/bin/site-publish/wwwroot"
else
	"$DOTNET" build "$HERE/OpenCiv1.Browser.csproj" -c Debug --disable-build-servers > "$HERE/bin/build-site.log"
	BUILT="$HERE/bin/Debug/net10.0-browser/wwwroot"
fi

rm -rf "$OUT"; mkdir -p "$OUT/art"
cp -r "$BUILT/." "$OUT/"
cp "$HERE"/wwwroot/* "$OUT/"
if compgen -G "$ART/*.png" > /dev/null; then cp "$ART"/*.png "$OUT/art/"; fi
(cd "$OUT/art" && ls | { grep -i '\.png$' || true; } | python3 -c 'import json,sys; print(json.dumps([l.strip() for l in sys.stdin if l.strip()]))' > index.json)
# no original game files: only our own artwork and the build
# (.js.map: the Debug build's JavaScript source maps, not game maps)
if find "$OUT" \( -iname "*.pic" -o -iname "*.pal" -o -iname "*.txt" -o -iname "*.sve" -o -iname "*.map" -o -iname "*.cv" \) ! -iname "*.js.map" | grep -q .; then echo "Original-format game files found in $OUT" >&2; exit 1; fi
echo "Site in $OUT ($(du -sh "$OUT" | cut -f1)), $(ls "$OUT/art" | grep -c png) pictures"
