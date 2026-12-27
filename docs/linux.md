# Linux x64 · 2.0

[Download the package](../README.md#download), extract it and open **./Play**. Select the USA SLUS-01384 CUE or CHD. The game remembers the verified path and starts directly on future launches.

Use a glibc desktop with OpenGL drivers, libstdc++, libgcc and GTK 3/GLib. Keep `runtime` next to `Play`. Run `./install-desktop.sh` to register the app in your desktop menu. Keep the folder in place afterwards. For missing libraries, inspect `ldd runtime/nfd.so` and `ldd runtime/CastlevaniaChronicles`.

Press **Start** to change display settings, remap controls or enable cheats. See [Controls](../README.md#controls) for keyboard and mouse shortcuts.

For troubleshooting, [open setup](../README.md#saves-and-updates) and choose **Open logs**. Disc checks appear in `validate.log`. The game records performance and audio diagnostics in `run.log`. Review paths and other private details before sharing a log.

Build from source with `scripts/publish-linux.sh` after [recompiling the game](../README.md#building-from-source).
