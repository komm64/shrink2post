Shrink2Post adds a **Shrink2Post** submenu to the Windows File Explorer video
context menu.

Right-click a video, choose a target, and the post-ready result is copied to
the clipboard. Processing happens locally and Shrink2Post never uploads your
video.

Launching Shrink2Post from the Start menu opens About with these instructions.
Video selection and processing start from the Explorer right-click menu.

Automatic update checks run only after you start a post action. Shrink2Post
does not install a background service, tray application, or scheduled task.
You can also check manually from the About tab.

The per-user installation:

- installs files under `%LOCALAPPDATA%\Shrink2Post`;
- adds a Start menu shortcut;
- adds per-user Explorer context-menu registrations;
- registers a sparse application package for the primary Explorer menu on
  Windows 11 when Developer Mode is on (otherwise use **Show more options**);
  and
- stores Shrink2Post settings for the current Windows user.

During use, converted videos are stored in
`%LOCALAPPDATA%\komm64\Shrink2Post\Cache` so clipboard paste keeps working.
Options can open or clear this cache.

Uninstall from **Windows Settings > Apps > Installed apps > Shrink2Post >
Uninstall**. The uninstaller removes the application, shortcut, Explorer
registrations, sparse package registration, and Shrink2Post settings. Cached
output videos are retained; clear them from Options first if they are no longer
needed.

Privacy policy:
https://github.com/komm64/shrink2post/blob/main/PRIVACY.md

Code signing policy:
https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md
