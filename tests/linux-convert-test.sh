#!/usr/bin/env sh
# Converts a video with a packaged Linux build on the current X display, then
# checks that the result is on the clipboard and that the app exits afterwards.
# Needs ffmpeg and xclip. Without a display: xvfb-run -a sh <this script> ...
set -eu

if [ "$#" -ne 1 ]; then
    printf '%s\n' "usage: $0 <linux-tar-gzip>" >&2
    exit 2
fi

work_root=$(mktemp -d)
app_pid=

cleanup()
{
    if [ -n "$app_pid" ]; then
        kill "$app_pid" 2>/dev/null || true
    fi
    rm -rf -- "$work_root"
}
trap cleanup EXIT HUP INT TERM

fail()
{
    printf '%s\n' "FAIL $1" >&2
    cat "$work_root/app.log" >&2
    exit 1
}

tar -xzf "$1" -C "$work_root"
app="$work_root/Shrink2Post/Shrink2Post"
clip="$work_root/clip.webm"
export HOME="$work_root/home"
export XDG_DATA_HOME="$HOME/data" XDG_CONFIG_HOME="$HOME/config"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME"

"$app" --diagnostics
ffmpeg -v error -f lavfi -i testsrc2=size=1280x720:rate=60 \
    -f lavfi -i sine=frequency=440 -ac 2 -t 2 \
    -c:v libvpx-vp9 -deadline realtime -b:v 2M -c:a libopus "$clip"

"$app" --quick x "$clip" >"$work_root/app.log" 2>&1 &
app_pid=$!

copied=
tries=0
while [ -z "$copied" ]; do
    tries=$((tries + 1))
    [ "$tries" -le 60 ] || fail "no file on the clipboard after 60 seconds"
    kill -0 "$app_pid" 2>/dev/null || fail "the app ended before copying a file"
    sleep 1
    copied=$(timeout 5 xclip -selection clipboard -o -t text/uri-list \
        2>/dev/null | tr -d '\r' | grep '^file://.*\.mp4$' || true)
done
printf '%s\n' "PASS converted file is on the clipboard"

output=$(find "$XDG_DATA_HOME" -name '*.mp4')
codecs=$(ffprobe -v error -show_entries stream=codec_name -of csv=p=0 "$output" |
    paste -sd, -)
[ "$codecs" = h264,aac ] || fail "unexpected output codecs: $codecs"
printf '%s\n' "PASS output is H.264 and AAC"

printf 'other' | xclip -selection clipboard
tries=0
while kill -0 "$app_pid" 2>/dev/null; do
    tries=$((tries + 1))
    [ "$tries" -le 20 ] || fail "the app did not exit after losing the clipboard"
    sleep 1
done
wait "$app_pid" || fail "the app ended with an error"
app_pid=
printf '%s\n' "PASS the app exits when the clipboard is replaced"
