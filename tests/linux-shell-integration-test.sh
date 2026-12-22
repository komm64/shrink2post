#!/usr/bin/env sh
set -eu

if [ "$#" -ne 2 ]; then
    printf '%s\n' "usage: $0 <published-app-directory> <isolated-test-root>" >&2
    exit 2
fi

published_root=$1
test_root=$2
script_root=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)

export HOME="$test_root/home"
export XDG_DATA_HOME="$test_root/data"
export XDG_CONFIG_HOME="$test_root/config"
export XDG_BIN_HOME="$test_root/bin"

mkdir -p "$HOME" "$XDG_CONFIG_HOME/Thunar" "$XDG_DATA_HOME/applications"
cp "$script_root/fixtures/thunar-uca.xml" "$XDG_CONFIG_HOME/Thunar/uca.xml"
printf '%s\n' '[Desktop Entry]' > \
    "$XDG_DATA_HOME/applications/shrink2post.desktop"

sh "$published_root/install-local.sh"
installed_app="$XDG_DATA_HOME/shrink2post/Shrink2Post"

XDG_CURRENT_DESKTOP=GNOME "$installed_app" \
    --install-shell-integration \
    --shell-executable "$installed_app"
test -f "$XDG_DATA_HOME/applications/shrink2post.desktop"
test -z "$(grep '^MimeType=' \
    "$XDG_DATA_HOME/applications/shrink2post.desktop" || true)"

XDG_CURRENT_DESKTOP=UNKNOWN "$installed_app" \
    --install-shell-integration \
    --shell-executable "$installed_app"
grep -Fq 'MimeType=video/mp4;' \
    "$XDG_DATA_HOME/applications/shrink2post.desktop"

held_pid=
cleanup_held_process()
{
    if [ -n "$held_pid" ]; then
        kill "$held_pid" 2>/dev/null || true
        wait "$held_pid" 2>/dev/null || true
    fi
}
trap cleanup_held_process EXIT HUP INT TERM

# Reinstalling must atomically replace an executable that is still mapped by a
# completed quick action retaining the X11 clipboard.
# Use a standalone interpreter binary: on Ubuntu 26.04 /bin/sleep is a
# multicall coreutils binary that refuses to run under another file name.
cp "$(command -v perl)" "$installed_app"
"$installed_app" -e 'sleep 30' &
held_pid=$!
sh "$published_root/install-local.sh"
kill "$held_pid"
wait "$held_pid" 2>/dev/null || true
held_pid=

snapshot()
{
    find "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" \
        -type f \
        ! -path '*/__pycache__/*' \
        -print0 \
        | sort -z \
        | xargs -0 sha256sum
}

snapshot > "$test_root/installed-first.sha256"
"$installed_app" \
    --install-shell-integration \
    --shell-executable "$installed_app"
snapshot > "$test_root/installed-second.sha256"
cmp "$test_root/installed-first.sha256" "$test_root/installed-second.sha256"

"$installed_app" \
    --shell-integration-status \
    --shell-executable "$installed_app"

python3 -m py_compile \
    "$XDG_DATA_HOME/nautilus-python/extensions/shrink2post.py" \
    "$XDG_DATA_HOME/nemo-python/extensions/shrink2post.py" \
    "$XDG_DATA_HOME/caja-python/extensions/shrink2post.py"

sh -n \
    "$XDG_DATA_HOME/nautilus/scripts/Shrink2Post/discord_10mb — Discord under 20 MB"

python3 - "$XDG_CONFIG_HOME/Thunar/uca.xml" <<'PY'
import sys
import xml.etree.ElementTree as ET

root = ET.parse(sys.argv[1]).getroot()
ids = [
    action.findtext("unique-id", "")
    for action in root.findall("action")
]
assert ids.count("user-owned-action") == 1, ids
assert len([item for item in ids if item.startswith("shrink2post-")]) == 6, ids
PY

test -f "$XDG_DATA_HOME/kio/servicemenus/shrink2post.desktop"
test -f "$XDG_DATA_HOME/kservices5/ServiceMenus/shrink2post.desktop"
test -f "$XDG_DATA_HOME/file-manager/actions/shrink2post-menu.desktop"
test -f "$XDG_DATA_HOME/contractor/shrink2post-discord_10mb.contract"
test -f "$XDG_DATA_HOME/contractor/shrink2post-options.contract"
grep -Fq 'Tooltip=Shrink2Post' \
    "$XDG_DATA_HOME/file-manager/actions/shrink2post-menu.desktop"
test -f "$XDG_DATA_HOME/applications/shrink2post.desktop"
grep -Fq \
    'NotShowIn=GNOME;KDE;XFCE;X-Cinnamon;MATE;LXDE;LXQt;Pantheon;Unity;' \
    "$XDG_DATA_HOME/applications/shrink2post.desktop"
grep -Fq 'X-KDE-Submenu=Shrink2Post' \
    "$XDG_DATA_HOME/kio/servicemenus/shrink2post.desktop"
grep -Fq '<submenu>Shrink2Post</submenu>' \
    "$XDG_CONFIG_HOME/Thunar/uca.xml"
test "$(od -An -tx1 -N3 "$XDG_CONFIG_HOME/Thunar/uca.xml" | tr -d ' ')" \
    != "efbbbf"

"$installed_app" \
    --uninstall-shell-integration \
    --shell-executable "$installed_app"

python3 - "$XDG_CONFIG_HOME/Thunar/uca.xml" <<'PY'
import sys
import xml.etree.ElementTree as ET

root = ET.parse(sys.argv[1]).getroot()
ids = [
    action.findtext("unique-id", "")
    for action in root.findall("action")
]
assert ids == ["user-owned-action"], ids
PY

test ! -e "$XDG_DATA_HOME/applications/shrink2post.desktop"
test ! -e "$XDG_DATA_HOME/kio/servicemenus/shrink2post.desktop"
test ! -e "$XDG_DATA_HOME/file-manager/actions/shrink2post-menu.desktop"
test ! -e "$XDG_DATA_HOME/nautilus-python/extensions/shrink2post.py"
test -z "$(find "$XDG_DATA_HOME" -name 'shrink2post.*.pyc' -print -quit)"

printf '%s\n' "Linux shell integration test passed."
