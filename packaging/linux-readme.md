# Shrink2Post for Linux

This is a self-contained build; a separate .NET installation is not required.
FFmpeg and the native desktop libraries used by Avalonia must be installed.

Debian/Ubuntu:

```sh
sudo apt update
sudo apt install ffmpeg libx11-6 libice6 libsm6 libfontconfig1
```

For Nautilus' direct submenu on Debian/Ubuntu, also install
`python3-nautilus`. Nemo and Caja use the matching Python extension package
provided by the distribution; the local installer reports its package hint
when the active file manager binding is missing.

Fedora:

```sh
sudo dnf install ffmpeg libX11 libICE libSM fontconfig
```

Run directly:

```sh
chmod +x Shrink2Post install-local.sh
./Shrink2Post --diagnostics
./Shrink2Post
```

Install for the current user, including right-click menus:

```sh
./install-local.sh
```

On a video, the native right-click submenu is **Shrink2Post**:

- Dolphin and Krusader use KDE service menus.
- Thunar uses custom actions.
- PCManFM and PCManFM-Qt use file-manager actions.
- Nautilus, Nemo, and Caja use their Python extension API when the matching
  distribution extension package is installed. A **Scripts > Shrink2Post**
  fallback is installed as well.
- Pantheon Files uses Contractor actions.
- Other desktop sessions can use **Open With > Shrink2Post**. The installer
  registers this MIME fallback only when `XDG_CURRENT_DESKTOP` does not name a
  desktop covered by the native integrations above, avoiding a duplicate
  context-menu entry. Reinstall the integration after switching desktop
  environments.

The installer does not stop or restart a running file manager. Close and reopen
it once after installation if the menu is not visible immediately.

On Ubuntu 22.04 ARM64, the distribution's `python3-nautilus` package can look
for `libpython3.10.so.1.0` outside its multiarch directory. If Nautilus logs
`g_module_open libpython failed`, verify both paths and add the missing link:

```sh
test -e /usr/lib/aarch64-linux-gnu/libpython3.10.so.1.0
sudo ln -s /usr/lib/aarch64-linux-gnu/libpython3.10.so.1.0 \
  /usr/lib/libpython3.10.so.1.0
```

You can reinstall or remove only the right-click integration from Options, or
from a terminal:

```sh
./Shrink2Post --install-shell-integration
./Shrink2Post --uninstall-shell-integration
```

You can also pass a video path:

```sh
./Shrink2Post /path/to/video.webm
```

Settings are stored below the platform application-data directory. Converted
videos remain in Shrink2Post's dedicated cache so they can be pasted after the
application closes.

File clipboard support depends on the desktop environment. X11 and XWayland are
the default backend; native Wayland support in Avalonia 12.1 remains
experimental. In a minimal X11 session without a `CLIPBOARD_MANAGER` owner,
Shrink2Post hides its quick-processing window after copying and keeps the
lightweight process alive only while it owns the clipboard. It exits when
another application replaces the clipboard contents or the session ends. If
clipboard ownership cannot be observed through X11 (for example a native
Wayland backend or a system without `libX11`), the hidden process keeps the
copied file available for up to 10 minutes and then exits.
