#!/usr/bin/env sh
# Converts a video with a packaged Linux build on a headless sway. Its XWayland
# owns the CLIPBOARD_MANAGER selection but stores nothing, so the app itself has
# to keep the copied file pasteable until something else is copied.
# Needs ffmpeg, python3, sway, wl-clipboard, xclip and Xwayland.
set -eu

if [ "$#" -ne 1 ]; then
    printf '%s\n' "usage: $0 <linux-x64-tar-gzip>" >&2
    exit 2
fi

work_root=$(mktemp -d)
sway_pid=
app_pid=

cleanup()
{
    for pid in $app_pid $sway_pid; do
        kill "$pid" 2>/dev/null || true
    done
    rm -rf -- "$work_root"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

fail()
{
    printf '%s\n' "FAIL $1" >&2
    cat "$work_root"/*.log >&2
    exit 1
}

# wait_for <tries, one per second> <failure message> <command>
wait_for()
{
    tries=0
    until "$3"; do
        tries=$((tries + 1))
        [ "$tries" -le "$1" ] || fail "$2"
        sleep 1
    done
}

displays_are_known()
{
    [ "$(wc -l <"$work_root/displays")" -eq 2 ]
}

clipboard_manager_is_owned()
{
    timeout 5 python3 - <<'EOF'
import ctypes
import sys

x11 = ctypes.CDLL("libX11.so.6")
x11.XOpenDisplay.restype = ctypes.c_void_p
x11.XInternAtom.argtypes = [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_int]
x11.XInternAtom.restype = ctypes.c_ulong
x11.XGetSelectionOwner.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
x11.XGetSelectionOwner.restype = ctypes.c_ulong
display = x11.XOpenDisplay(None)
if not display:
    sys.exit(1)
manager = x11.XInternAtom(display, b"CLIPBOARD_MANAGER", 0)
sys.exit(0 if x11.XGetSelectionOwner(display, manager) else 1)
EOF
}

file_uri()
{
    timeout 5 "$@" 2>/dev/null | tr -d '\r' | grep '^file://.*\.mp4$' || true
}

x11_file()
{
    file_uri xclip -selection clipboard -o -t text/uri-list
}

wayland_file()
{
    file_uri wl-paste -t text/uri-list
}

file_is_copied()
{
    kill -0 "$app_pid" 2>/dev/null || fail "the app ended before copying a file"
    copied=$(x11_file)
    [ -n "$copied" ]
}

app_has_ended()
{
    ! kill -0 "$app_pid" 2>/dev/null
}

tar -xzf "$1" -C "$work_root"
app="$work_root/Shrink2Post/Shrink2Post"
clip="$work_root/clip.webm"
export HOME="$work_root/home"
export XDG_DATA_HOME="$HOME/data" XDG_CONFIG_HOME="$HOME/config"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME"
if [ -z "${XDG_RUNTIME_DIR:-}" ]; then
    export XDG_RUNTIME_DIR="$work_root/runtime"
    mkdir -m 700 "$XDG_RUNTIME_DIR"
fi

ffmpeg -v error -f lavfi -i testsrc2=size=1280x720:rate=60 \
    -f lavfi -i sine=frequency=440 -ac 2 -t 2 \
    -c:v libvpx-vp9 -deadline realtime -b:v 2M -c:a libopus "$clip"

# sway tells its own children which displays it opened.
: >"$work_root/displays"
cat >"$work_root/sway.conf" <<EOF
xwayland force
output HEADLESS-1 resolution 1280x800
exec printenv WAYLAND_DISPLAY DISPLAY > "$work_root/displays"
EOF
WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1 \
    sway -c "$work_root/sway.conf" >"$work_root/sway.log" 2>&1 &
sway_pid=$!
wait_for 20 "sway did not start with XWayland" displays_are_known
WAYLAND_DISPLAY=$(sed -n 1p "$work_root/displays")
DISPLAY=$(sed -n 2p "$work_root/displays")
export WAYLAND_DISPLAY DISPLAY
wait_for 20 "nothing owns CLIPBOARD_MANAGER on sway's XWayland" \
    clipboard_manager_is_owned
printf '%s\n' "PASS sway's XWayland owns CLIPBOARD_MANAGER"

"$app" --quick x "$clip" >"$work_root/app.log" 2>&1 &
app_pid=$!
wait_for 60 "no file on the clipboard after 60 seconds" file_is_copied
printf '%s\n' "PASS converted file is on the clipboard"

sleep 5
! app_has_ended || fail "the app ended within 5 seconds of copying"
[ "$(x11_file)" = "$copied" ] || fail "an X11 client cannot paste the file"
[ "$(wayland_file)" = "$copied" ] || fail "a Wayland client cannot paste the file"
printf '%s\n' "PASS X11 and Wayland clients can paste the file 5 seconds later"

timeout 5 wl-copy other || fail "wl-copy could not replace the clipboard"
wait_for 20 "the app did not exit after losing the clipboard" app_has_ended
wait "$app_pid" || fail "the app ended with an error"
app_pid=
printf '%s\n' "PASS the app exits when the clipboard is replaced"
