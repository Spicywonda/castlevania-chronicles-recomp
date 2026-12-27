<p align="center">
  <img src="docs/images/recomp-poster.png" alt="Castlevania Chronicles Recomp" width="100%">
</p>

# Castlevania Chronicles Recomp 2.0

Play the US PlayStation release of *Castlevania Chronicles* on Windows, macOS and Linux. Version 2.0 brings display settings, control remapping and cheats into the game. Pause during a stage to change them without leaving your run.

[Release notes](https://github.com/Spicywonda/castlevania-chronicles-recomp/releases/tag/v2.0.0) · [First launch](#first-launch) · [Controls](#controls) · [Saves](#saves-and-updates) · [Report a problem](#reporting-a-problem)

## Download

**You need your own US disc image (SLUS-01384).** The game disc is not included. Each package includes the .NET runtime.

| Platform | Download 2.0.0 | Open after extraction |
| --- | --- | --- |
| Windows · x64 | [Windows ZIP](https://github.com/Spicywonda/castlevania-chronicles-recomp/releases/download/v2.0.0/CastlevaniaChronicles-2.0.0-win-x64.zip) | `Play.exe` |
| macOS 14+ · Apple Silicon | [macOS ZIP](https://github.com/Spicywonda/castlevania-chronicles-recomp/releases/download/v2.0.0/CastlevaniaChronicles-2.0.0-osx-arm64.zip) | `Castlevania Chronicles.app` |
| Linux · x64 | [Linux tar.gz](https://github.com/Spicywonda/castlevania-chronicles-recomp/releases/download/v2.0.0/CastlevaniaChronicles-2.0.0-linux-x64.tar.gz) | `./Play` |

[SHA-256 checksums](https://github.com/Spicywonda/castlevania-chronicles-recomp/releases/download/v2.0.0/SHA256SUMS-2.0.0.txt) · Platform guides for [Windows](docs/windows.md), [macOS](docs/macos.md) and [Linux](docs/linux.md)

## First launch

1. Extract the entire archive into a writable folder. On Windows and Linux, keep `runtime` beside `Play`.
2. Open the application and select or drop your `.cue` or `.chd` file. For a multi-track dump, select the CUE and keep all referenced BIN files together.
3. Wait for disc verification and code preparation. The game starts automatically. Future launches use the saved path while the disc remains accessible.

**Using RecompLauncher?** The packages include an [Easy Setup profile](recomplauncher.json). Choose your disc in [RecompLauncher](https://recomplauncher.com/game/castlevania-chronicles-recomp). It manages updates and keeps the game's settings, logs, mods and memory cards in its own `recompdata` folder.

## Controls

Open **OPTION → RECOMP OPTION** from the title screen or press **Start** during play. The desktop menu bar stays hidden until you press **F1**.

| Action | Keyboard and mouse | Controller |
| --- | --- | --- |
| Pause or resume gameplay | Enter or click **Resume** while paused | Start |
| Navigate menus | Arrow keys or point at a row | D-pad |
| Choose an item | Left click or Space | Cross / A |
| Go back | Escape or right click | Circle / B |
| Enter a player name | Type A–Z or spaces, Backspace to delete, Enter to finish | Navigate the on-screen keyboard and choose **Finish** |

Names use the original eight-character format. In **Name Delete**, double-click the name to confirm deletion.

**Remapping.** Choose **Controls**, select an action and press its new key, mouse button or gamepad button. Assigning an occupied button swaps the two actions. Keyboard and controller layouts save separately. Press Escape to cancel a binding.

**Display.** Choose 4:3 or experimental 16:9, switch fullscreen or adjust VSync. **F8** toggles widescreen and **F11** toggles fullscreen. The original menus and movies stay in 4:3.

**Cheats.** Infinite health, hearts, lives and invincibility start disabled each session. **Disable All** clears them together. Falls and instant death still apply. [Cheat behavior](docs/cheats.md)

## Saves and updates

Back up your memory cards before upgrading. With the game closed, run `Play.exe --setup`, `./Play --setup` or `open -a "Castlevania Chronicles" --args --setup` to change discs, import a 128 KiB card or open the logs. The standalone launcher checks for [updates](docs/auto-updates.md) in the background.

RecompLauncher and standalone installations keep separate saves. To migrate a card, close the game and copy it into an unused slot in the destination data folder. The default filenames are `carda.sav` and `cardb.sav`.

<details>
<summary>Portable installations</summary>

Keep the application and its data together on a writable drive. Before starting Play, create an empty sibling folder with the installation folder's exact name followed by `.data`. For example, place `CastlevaniaChronicles-win-x64` and `CastlevaniaChronicles-win-x64.data` side by side. On macOS include the full bundle name, for example `Castlevania Chronicles.app.data`.

Move both together. Memory cards, settings, logs and updater state stay in the data folder across application updates. To carry the disc selection between devices, keep the disc on the same drive and select it through Play. To bring existing saves, close the game and copy your memory cards into the data folder before starting.

</details>

## Compatibility

All eight stages have widescreen support. **4:3 is the default**. Wider views can expose scenery seams and abrupt scripted enemy entrances. Enable 16:9 before entering a room to see the earlier enemy activation. [Widescreen notes](docs/widescreen.md)

Gameplay testing has focused on Apple Silicon. The Windows and Linux packages still need native testing with physical controllers, audio devices and boss transitions. Full playthroughs across all three platforms remain unverified. Windows users have reported higher CPU usage with adaptive VSync.

## Reporting a problem

Use **Open logs** in disc setup (`--setup`) and attach `run.log` to an issue. Include:

- Your version, OS, CPU and GPU.
- Original or Arrange mode, stage and the exact steps to reproduce.
- Enabled cheats and display settings.
- A short recording if the problem is visual or audible.

Review logs before sharing. Do not upload disc images, extracted game data, generated game code, RAM dumps or game audio captures. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Building from source

Built with [RecompOne](https://github.com/BlackLabelHQ/RecompOne), pinned to `d81dec8c9622fdcd0865d73588a3baa8d3c3a605`. Local runtime changes are maintained in `patches/runtime/`.

You need Git, Bash, Python 3, the .NET SDK specified in `global.json`, and your own USA disc. Put the CUE at `disc/chronicles.cue`, with its referenced BIN files available.

```sh
git submodule update --init --recursive
./scripts/recompile.sh
./scripts/run-macos.sh
```

To create a standalone package:

```sh
./scripts/publish-desktop.sh win-x64
./scripts/publish-desktop.sh osx-arm64
./scripts/publish-desktop.sh linux-x64
```

macOS packaging requires Apple's signing and packaging tools. Build outputs are written to `artifacts/desktop/`. Disc data, generated code and build outputs are excluded from Git.

<details>
<summary>Automated checks</summary>

```sh
./scripts/apply-runtime-patches.sh
./scripts/dotnet.sh run --project tests/RuntimeChecks -c Release
./scripts/dotnet.sh run --project tests/AudioChecks -c Release
./scripts/dotnet.sh run --project tests/CheatChecks -c Release
./scripts/dotnet.sh run --project tests/ControlsChecks -c Release
./scripts/dotnet.sh run --project tests/RespawnChecks -c Release
./scripts/dotnet.sh run --project tests/HardResetChecks -c Release
./scripts/dotnet.sh run --project tests/WarmupChecks -c Release
./scripts/dotnet.sh run --project tests/SoundBankChecks -c Release
./scripts/dotnet.sh run --project tests/LauncherChecks -c Release
./scripts/dotnet.sh run --project tests/ExtrasChecks -c Release
./scripts/dotnet.sh run --project tests/WidescreenChecks -c Release
```

</details>

## Credits

Maintained by [Spicywonda](https://github.com/Spicywonda), using RecompOne and its upstream contributors' work. See the bundled dependency licenses.

Castlevania and the supplied promotional artwork belong to their respective rights holders. This is an unofficial fan project and is not affiliated with or endorsed by Konami. You must provide your own disc image.
