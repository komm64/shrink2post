#!/usr/bin/env sh
set -eu

script_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
data_root=${XDG_DATA_HOME:-"$HOME/.local/share"}
app_root="$data_root/shrink2post"
bin_root=${XDG_BIN_HOME:-"$HOME/.local/bin"}
icon_root="$data_root/icons/hicolor/256x256/apps"

mkdir -p "$app_root" "$bin_root" "$icon_root"

if [ "$script_dir" != "$app_root" ]; then
    for source_path in "$script_dir"/*; do
        if [ "$(basename "$source_path")" = "Shrink2Post" ]; then
            continue
        fi

        cp -a "$source_path" "$app_root/"
    done

    executable_update="$app_root/.Shrink2Post.update.$$"
    cp -a "$script_dir/Shrink2Post" "$executable_update"
    mv -f "$executable_update" "$app_root/Shrink2Post"
fi

chmod +x "$app_root/Shrink2Post"
ln -sfn "$app_root/Shrink2Post" "$bin_root/shrink2post"
cp "$app_root/shrink2post.png" "$icon_root/shrink2post.png"

"$app_root/Shrink2Post" \
    --install-shell-integration \
    --shell-executable "$app_root/Shrink2Post"

if command -v nautilus >/dev/null 2>&1; then
    printf '%s\n' \
        "Nautilus note: the direct submenu uses python3-nautilus; a Scripts fallback is also installed."
    if [ "$(uname -m)" = "aarch64" ] \
        && [ ! -e /usr/lib/libpython3.10.so.1.0 ] \
        && [ -e /usr/lib/aarch64-linux-gnu/libpython3.10.so.1.0 ]; then
        printf '%s\n' \
            "Ubuntu 22.04 ARM64 note: if Nautilus reports g_module_open libpython failed, see README-LINUX.md."
    fi
fi
if command -v nemo >/dev/null 2>&1; then
    printf '%s\n' \
        "Nemo note: the direct submenu uses nemo-python/python-nemo; a Scripts fallback is also installed."
fi
if command -v caja >/dev/null 2>&1; then
    printf '%s\n' \
        "Caja note: the direct submenu uses caja-python/python-caja; a Scripts fallback is also installed."
fi

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$data_root/applications" >/dev/null 2>&1 || true
fi

printf '%s\n' "Installed Shrink2Post."
printf '%s\n' "Executable: $bin_root/shrink2post"
printf '%s\n' "Close and reopen the file manager if the right-click menu is not visible yet."
printf '%s\n' "If that directory is not on PATH, run: $app_root/Shrink2Post"
