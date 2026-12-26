#!/usr/bin/env sh
# Converts videos with a packaged Linux build on the current X display, then
# checks that each result is on the clipboard and that the app exits afterwards.
# Needs dbus-run-session, ffmpeg and xclip.
# Without a display: xvfb-run -a sh <this script> ...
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
        -of default=nw=1:nk=1 "$1"
}

# Prints the coded size, and the rotation if there is one.
geometry()
{
    ffprobe -v error -select_streams v:0 \
        -show_entries stream=width,height:stream_side_data=rotation \
        -of default=nw=1 "$1" | paste -sd, -
}

media_info()
{
    ffprobe -v error -show_format -show_streams -show_chapters "$1"
}

# Hashes the packets, so equal hashes also mean equal captions, picture timing
# and recovery points.
stream_hashes()
{
    ffmpeg -v error -i "$1" -map 0:v -map 0:a -c copy -f streamhash -hash md5 -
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
    # Not csv: it adds an empty field for a stream with rotation.
    codecs=$(ffprobe -v error -show_entries stream=codec_name \
        -of default=nw=1:nk=1 "$output" | paste -sd, -)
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

# #28: a desktop portal that never starts must not delay the copy. D-Bus waits
# two minutes for it, longer than check_conversion does.
mkdir -p "$XDG_DATA_HOME/dbus-1/services"
cat >"$XDG_DATA_HOME/dbus-1/services/org.freedesktop.portal.Desktop.service" <<EOF
[D-BUS Service]
Name=org.freedesktop.portal.Desktop
Exec=/bin/sleep 130
EOF
real_app=$app
app="$work_root/app-with-stuck-portal"
printf '%s\n' '#!/bin/sh' "exec dbus-run-session -- '$real_app' \"\$@\"" >"$app"
chmod +x "$app"
check_conversion x "$work_root/clip.webm"
app=$real_app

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

# #18: plain.mp4 can be copied. The MOV needs conversion, and so does the MP4 with
# a location in the H.264 SEI, where some cameras write it. No output may keep the
# source's metadata. Open GOPs can only be seeked with the recovery points.
location=+12.3456-065.4321/
sei_location=LAT12.3456LON-65.4321
sei_uuid=086f3693-b7b3-4f2c-9653-21492feee5b8
printf '%s\n' ';FFMETADATA1' '[CHAPTER]' TIMEBASE=1/1000 START=0 END=1000 \
    'title=Secret chapter' >"$work_root/chapters.txt"
for source in plain.mp4 plain.mov sei.mp4; do
    plain="$work_root/$source"
    tagged="$work_root/tagged-$source"
    stream_filter=null
    [ "$source" != sei.mp4 ] ||
        stream_filter="h264_metadata=sei_user_data=$sei_uuid+$sei_location"
    make_clip testsrc2=size=640x360:rate=30 "$plain" \
        -c:v libx264 -x264-params open-gop=1:keyint=15:bframes=3 \
        -pix_fmt yuv420p -c:a aac
    ffmpeg -v error -display_rotation 90 -i "$plain" \
        -i "$work_root/chapters.txt" -map 0 -map_chapters 1 -c copy \
        -metadata location="$location" -metadata title="Secret title" \
        -metadata comment="Secret comment" \
        -bsf:v "$stream_filter" "$tagged"
    info=$(media_info "$tagged")
    for value in "$location" "Secret title" "Secret comment" "Secret chapter" \
        rotation=; do
        case $info in
            *"$value"*) ;;
            *) fail "$tagged has no $value" ;;
        esac
    done
    [ "$source" != sei.mp4 ] || grep -aqF -e "$sei_location" "$tagged" ||
        fail "$tagged has no location in its H.264 stream"

    check_conversion discord-10mb "$tagged"
    info=$(media_info "$output")
    case $info in
        *"$location"* | *Secret* | *'[CHAPTER]'*)
            fail "$name: the output has metadata from the source" ;;
    esac
    if grep -aqF -e "$location" -e "$sei_location" "$output"; then
        fail "$name: the output file contains the location"
    fi

    if [ "$source" = plain.mp4 ]; then
        [ "$output" != "$tagged" ] || fail "$name: the source file was copied"
        [ "$(stream_hashes "$output")" = "$(stream_hashes "$tagged")" ] ||
            fail "$name: the picture or sound changed"
        expected=$(geometry "$tagged")
    else
        expected=width=360,height=640
    fi
    actual=$(geometry "$output")
    [ "$actual" = "$expected" ] || fail "$name: $actual instead of $expected"
    printf '%s\n' "PASS $name: no source metadata, and the picture is upright"
done

# #18: a video that needs no conversion is converted when copying it fails, or
# when the copy cannot be read.
real_ffmpeg=$(command -v ffmpeg)
mkdir "$work_root/bad-copy"
ln -s "$(command -v ffprobe)" "$work_root/bad-copy/ffprobe"
cat >"$work_root/bad-copy/ffmpeg" <<EOF
#!/bin/sh
case " \$* " in
    *" -c copy "*".mp4 ")
        for output; do :; done
        printf 'broken' >"\$output"
        : >"$work_root/copy-tried"
        exit "\$COPY_EXIT_CODE" ;;
esac
exec "$real_ffmpeg" "\$@"
EOF
chmod +x "$work_root/bad-copy/ffmpeg"
export SHRINK2POST_FFMPEG="$work_root/bad-copy"
for COPY_EXIT_CODE in 1 0; do
    export COPY_EXIT_CODE
    rm -f -- "$work_root/copy-tried"
    check_conversion discord-10mb "$work_root/plain.mp4"
    [ -e "$work_root/copy-tried" ] || fail "$name: the app did not try to copy"
    [ "$(stream_hashes "$output")" != "$(stream_hashes "$work_root/plain.mp4")" ] ||
        fail "$name: the video was not converted"
    printf '%s\n' "PASS $name: converted after a bad copy (exit code $COPY_EXIT_CODE)"
done
