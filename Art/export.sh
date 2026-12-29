#!/bin/sh
set -eu
cd "$(dirname "$0")"
out=../Assets/Kitekiln/Resources
mkdir -p "$out"
i=0
for name in shards prism ward breeze atlas gust cargo dock tools kite; do
    inkscape icons.svg --export-area="$i:0:$((i+64)):64" -w 192 -o "$out/$name.png"
    i=$((i+64))
done
inkscape sky.svg -w 1170 -o "$out/sky.png"
