#!/usr/bin/env bash
# A short trailer for YouTube (the Nexus page links videos from there) from the harness films with sound
# (tools/film-with-sound.sh harness/showcase/films/film-{1,3,4,5,6,7}*.txt):
#   tools/nexus-trailer.sh <run folder>      -> release/media/trailer.mp4 (1920x1080, 30 fps, H.264 + AAC)
# Each clip gets one caption; a title card opens and an end card closes it.
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
RUN=${1:?usage: tools/nexus-trailer.sh <harness run folder>}
OUT="$ROOT/release/media"
mkdir -p "$OUT"
FONT=$(fc-match -f '%{file}' "DejaVu Sans:bold")
SERIF=$(fc-match -f '%{file}' "DejaVu Serif:bold")
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

# clip SOURCE START DURATION CAPTION [CROP]: one normalised segment with a caption at the bottom left.
n=0
clip() {
  local src=$1 start=$2 dur=$3 caption=$4 crop=${5:-}
  local vf="${crop:+$crop,}scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080,fps=30,format=yuv420p"
  vf="$vf,drawtext=fontfile=$FONT:text='$caption':x=80:y=h-150:fontsize=58:fontcolor=white:borderw=3:bordercolor=black@0.7"
  vf="$vf,fade=t=in:st=0:d=0.25,fade=t=out:st=$(awk "BEGIN{print $dur-0.25}"):d=0.25"
  n=$((n + 1))
  ffmpeg -nostdin -v error -y -ss "$start" -t "$dur" -i "$RUN/$src" -vf "$vf" \
    -af "aresample=48000,afade=t=in:d=0.1,afade=t=out:st=$(awk "BEGIN{print $dur-0.25}"):d=0.25" -ac 2 \
    -c:v libx264 -preset medium -crf 18 -c:a aac -b:a 192k "$TMP/$(printf %02d $n).mp4"
}

# card DURATION TITLE SUBTITLE: a dark card with silence.
card() {
  local dur=$1 title=$2 sub=$3
  n=$((n + 1))
  ffmpeg -nostdin -v error -y -f lavfi -i "color=c=0x15110d:s=1920x1080:r=30:d=$dur" \
    -f lavfi -i "anullsrc=r=48000:cl=stereo" -t "$dur" \
    -vf "drawtext=fontfile=$SERIF:text='$title':x=(w-tw)/2:y=h/2-110:fontsize=120:fontcolor=0xeadfcd,drawtext=fontfile=$FONT:text='$sub':x=(w-tw)/2:y=h/2+60:fontsize=48:fontcolor=0xd7b47a,fade=t=in:st=0:d=0.4,fade=t=out:st=$(awk "BEGIN{print $dur-0.4}"):d=0.4,format=yuv420p" \
    -c:v libx264 -preset medium -crf 18 -c:a aac -b:a 192k -shortest "$TMP/$(printf %02d $n).mp4"
}

card 3 "HEEL OF ACHILLES" "One cut. They never stand up again."
clip film-5-cry/cry-male-sound.mp4 0.4 4.5 "Cut the heel from behind"
clip film-7-instant/instant-sound.mp4 0.2 4.6 "A quarter die on the spot"
clip film-3-fates/fates-sound.mp4 0 9 "The rest go down for good"
clip film-1-sit/hunt-sound.mp4 0 6.7 "They crawl after you and swing" "crop=iw/2:ih:0:0"
clip film-1-sit/bleed-sound.mp4 20 13.4 "Until they bleed out"
clip film-4-rules/rules-sound.mp4 0.5 6.9 "Practice with heel zones and hit markers"
card 4 "HEEL OF ACHILLES" "Blade and Sorcery 1.4  -  every setting in the Mod Menu"

ls "$TMP"/*.mp4 | sed "s/^/file '/; s/$/'/" > "$TMP/list.txt"
ffmpeg -nostdin -v error -y -f concat -safe 0 -i "$TMP/list.txt" -c copy -movflags +faststart "$OUT/trailer.mp4"
echo "$OUT/trailer.mp4 ($(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT/trailer.mp4") s, $(du -k "$OUT/trailer.mp4" | cut -f1) KB)"
