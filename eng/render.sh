#!/usr/bin/env bash
# Renders the real Avalonia UI to PNG files on Linux: builds tools/Blocker.UI.Render and runs it on Avalonia.Headless with the Skia
# renderer, no display server and no Wine. One process renders every scenario of tools/Blocker.UI.Render/scenarios.json.
# Usage: eng/render.sh [--only name1,name2] [--out dir]      (default output: artifacts/renders)
#        eng/render.sh --explore [seeds] [steps]              random usage of the real window, e.g. --explore 1-50 300 -> artifacts/explore/report.md
# Needs: dotnet SDK; ImageMagick (convert, montage) for the animation GIFs and filmstrips. Fonts: Inter is bundled with the app.
set -euo pipefail
cd "$(dirname "$0")/.."
repo="$(pwd)"
out="$repo/artifacts/renders"
passthrough=()
explore=""
out_given=""
while [ $# -gt 0 ]; do
  case "$1" in
    --explore) explore="${2:-1-10} ${3:-200}"; shift $(( $# >= 3 ? 3 : $# )) ;;
    --out) out="$(realpath -m "$2")"; out_given=1; shift 2 ;;
    --only) passthrough+=(--only "$2"); shift 2 ;;
    *) echo "unknown option $1 (use --only a,b and --out dir)" >&2; exit 2 ;;
  esac
done

export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_TieredPGO=0
scenarios="$repo/tools/Blocker.UI.Render/scenarios.json"
now_ms() { date +%s%3N; }
total_start=$(now_ms)

mkdir -p "$repo/artifacts"
echo "build harness"
start=$(now_ms)
dotnet build tools/Blocker.UI.Render -c Release -m:2 --disable-build-servers -v quiet -nologo > "$repo/artifacts/render-build.log" 2>&1 \
  || { cat "$repo/artifacts/render-build.log"; exit 1; }
build_ms=$(( $(now_ms) - start ))

if [ -n "$explore" ]; then
  [ -n "$out_given" ] || out="$repo/artifacts/explore"
  mkdir -p "$out"
  read -r seed_range steps <<< "$explore"
  first="${seed_range%-*}"; last="${seed_range#*-}"
  dll="$repo/artifacts/bin/Blocker.UI.Render/release/Blocker.UI.Render.dll"
  # One process per seed (a hung seed cannot take the others down); EXPLORE_JOBS seeds run at the same time; seeds that already have a result.json are skipped, so an interrupted run resumes.
  seq "$first" "$last" | xargs -P "${EXPLORE_JOBS:-3}" -I{} sh -c '[ -f "$4/$(printf %03d "$2")/result.json" ] || dotnet "$1" --explore --seeds "$2" --steps "$3" --out "$4" < /dev/null || true' _ "$dll" {} "$steps" "$out"
  dotnet "$dll" --explore --report-only --out "$out" < /dev/null
  exit $?
fi

mkdir -p "$out"
rm -rf "$out"/*.png "$out/anim"
echo "render -> $out"
start=$(now_ms)
status=0
log="$out/render.log"
timeout 900 dotnet "$repo/artifacts/bin/Blocker.UI.Render/release/Blocker.UI.Render.dll" --out "$out" --scenarios "$scenarios" "${passthrough[@]}" < /dev/null > "$log" 2>&1 || status=$?
cat "$log"
render_ms=$(( $(now_ms) - start ))
count=$(find "$out" -maxdepth 1 -name '*.png' | wc -l)

# Animated shots: a GIF for people and a numbered filmstrip (one image, frames in order) for agents, who see only a GIF's first frame.
for frames in "$out"/anim/*/; do
  [ -d "$frames" ] || continue
  name=$(basename "$frames")
  convert -delay 30 -loop 0 "$frames"*.png -resize 50% "$out/anim/$name.gif"
  montage -font "$(fc-match -f '%{file}' sans)" -label '%t' "$frames"*.png -resize 30% -tile 4x -geometry +6+6 -background '#111' -fill '#ccc' "$out/anim/$name-strip.png"
  echo "animation $name: $(find "$frames" -name '*.png' | wc -l) frames -> anim/$name.gif, anim/$name-strip.png"
done
echo "build ${build_ms} ms, render process ${render_ms} ms, script total $(( $(now_ms) - total_start )) ms, ${count} images in ${out}"
[ "$status" = 0 ] && [ "$count" -gt 0 ]
