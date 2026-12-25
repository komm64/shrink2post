#!/usr/bin/env sh
# Converts videos with a packaged Linux build on the current X display, then
# checks that each result is on the clipboard and that the app exits afterwards.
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

pixel_format()
{
    ffprobe -v error -select_streams v:0 -show_entries stream=pix_fmt \
        -of csv=p=0 "$1"
}

# usage: check_conversion <preset> <video>
check_conversion()
{
    name="$(basename "$2") ($1)"
    "$app" --quick "$1" "$2" >"$work_root/app.log" 2>&1 &
    app_pid=$!

    copied=
    tries=0
    while [ -z "$copied" ]; do
        tries=$((tries + 1))
        [ "$tries" -le 60 ] || fail "$name: no file on the clipboard after 60 seconds"
        kill -0 "$app_pid" 2>/dev/null ||
            fail "$name: the app ended before copying a file"
        sleep 1
        copied=$(timeout 5 xclip -selection clipboard -o -t text/uri-list \
            2>/dev/null | tr -d '\r' | grep '^file://.*\.mp4$' || true)
    done
    printf '%s\n' "PASS $name: converted file is on the clipboard"

    # The cache keeps earlier outputs, so check the file that was copied.
    output=${copied#file://}
    codecs=$(ffprobe -v error -show_entries stream=codec_name -of csv=p=0 "$output" |
        paste -sd, -)
    [ "$codecs" = h264,aac ] || fail "$name: unexpected output codecs: $codecs"
    format=$(pixel_format "$output")
    [ "$format" = yuv420p ] || fail "$name: unexpected output pixel format: $format"
    printf '%s\n' "PASS $name: output is H.264 (yuv420p) and AAC"

    printf 'other' | xclip -selection clipboard
    tries=0
    while kill -0 "$app_pid" 2>/dev/null; do
        tries=$((tries + 1))
        [ "$tries" -le 20 ] ||
            fail "$name: the app did not exit after losing the clipboard"
        sleep 1
    done
    wait "$app_pid" || fail "$name: the app ended with an error"
    app_pid=
    printf '%s\n' "PASS $name: the app exits when the clipboard is replaced"
}

# usage: make_clip <video source> <output> <ffmpeg output options>
make_clip()
{
    video=$1
    clip=$2
    shift 2
    ffmpeg -v error -f lavfi -i "$video" \
        -f lavfi -i sine=frequency=440 -ac 2 -t 2 "$@" "$clip"
}

: >"$work_root/app.log"
tar -xzf "$1" -C "$work_root"
app="$work_root/Shrink2Post/Shrink2Post"
export HOME="$work_root/home"
export XDG_DATA_HOME="$HOME/data" XDG_CONFIG_HOME="$HOME/config"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME"

"$app" --diagnostics

make_clip testsrc2=size=1280x720:rate=60 "$work_root/clip.webm" \
    -c:v libvpx-vp9 -deadline realtime -b:v 2M -c:a libopus
check_conversion x "$work_root/clip.webm"

# #19: full-range video, as recorded by phones.
make_clip testsrc2=size=1280x720:rate=30 "$work_root/full-range.mp4" \
    -vf scale=out_range=pc,format=yuvj420p -c:v libx264 -color_range pc -c:a aac
format=$(pixel_format "$work_root/full-range.mp4")
[ "$format" = yuvj420p ] || fail "the full-range source is $format, not yuvj420p"
check_conversion discord-10mb "$work_root/full-range.mp4"

# #20: the plain testsrc pattern keeps the source below the minimum bitrate.
make_clip testsrc=size=640x360:rate=30 "$work_root/small.mov" \
    -c:v libx264 -pix_fmt yuv420p -c:a aac
check_conversion discord-10mb "$work_root/small.mov"
