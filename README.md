# SplitPlay

SplitPlay is a Windows x64 app for arranging separate game windows across one or more displays.

**[Download SplitPlay Setup for Windows 11 x64](https://github.com/Bin2hellnbak/SplitPlay/releases/latest/download/SplitPlay-Setup.exe)**

Open **SplitPlay-Setup.exe**, choose **Install**, then **Finish**. SplitPlay opens on the game selection screen. The installer adds desktop and Start menu shortcuts for your account. The required .NET and Windows App SDK runtimes are included. Windows may display a warning because the app is unsigned.

Already using a portable copy with in-app updates? Keep using it. Installing Setup would create a second copy.

[Portable ZIP](https://github.com/Bin2hellnbak/SplitPlay/releases/latest/download/SplitPlay-win-Portable.zip) · [Release notes and other versions](https://github.com/Bin2hellnbak/SplitPlay/releases)

## In-app updates

Both versions check stable GitHub releases on launch. Use **Check for updates** on the game selection screen to retry. Restore active game windows before updating. **Later** keeps the current version. **Update and restart** downloads and applies the update after SplitPlay closes. Saved player preferences live outside the application folder.

Version 0.1.0 needs one manual upgrade using Setup or the portable ZIP. For the ZIP, extract everything into a fresh writable folder and use the top-level SplitPlay.exe. The updater can rebuild its first patch cache from local files. It can download a full package if a patch is unavailable or fails. Leave enough disk space for a package and a second copy during updates.

## Playing Minecraft

1. Choose Minecraft Java Edition. Start one instance per player in any launcher, before or after opening SplitPlay. Select each running window in its player row. Shortcuts offers an optional CurseForge link. Use separate profile folders and avoid opening the same local world twice. For shared play, join the same server or LAN game.
2. Apply layout automatically sends F11 to fullscreen Minecraft windows and checks the result. If a mod or custom key binding prevents switching, leave fullscreen manually and retry. In each game, use F3 + P to disable pausing when focus is lost.
3. Choose 2 to 32 players using the + and − buttons or the player menu. Grid fills one display. All displays distributes players across the connected monitors. Moving an Auto grid player to a different display reflows the grid on both screens. Each player needs a separate game window. Available memory, game restrictions, screen size and controller support may limit how many instances are playable. Game windows are listed by process ID and title, initially in launch order. Use Focus to check each one.
4. Choose a layout or set each region individually. Display numbers follow the Windows display device order. Enable Cover taskbar before applying to place games above the taskbar while playing. Alt+Tab to another app releases the windows from the top layer. Switching back brings them forward again.
5. Press a gamepad button to identify it, select a controller mode and assign the inputs. See Controller input below.
6. Apply layout. The keyboard player's window gets focus. If focus changes, use Focus again. Keep SplitPlay open. Restore windows or exit normally to undo the placement. SplitPlay sends F11 again to games it switched from fullscreen.

Use Games to return to the catalog. Browsing keeps an applied layout in place. Restore windows before changing games. Search matches game titles and editions. Window and controller scanning only runs on the setup screen.

No accounts, launch tokens or Minecraft files are read or modified. Custom Java GLFW games may appear in the list. Only select Minecraft windows.

## Call of Duty: Black Ops II

Choose Multiplayer, Zombies or Campaign on the BO2 card. Each mode has its own Steam entry. Install in Steam opens the selected entry and leaves installation to Steam. Steam reused the first Zombies session in testing. Launch one window is the default. Try multiple copies explicitly requests additional windows, with a warning after 12 seconds if no new copy appears. SplitPlay can arrange distinct existing windows. It cannot turn a single Zombies process into two independent players. If another copy cannot start, SplitPlay stops and leaves the running game alone. Campaign opens a single window without changing the shared player count. SplitPlay does not edit game files or Steam launch settings.

## Call of Duty: Black Ops III

Select Black Ops III in the game library. Install in Steam opens the Steam installation prompt for app 311210. Steam handles installation and account checks.

After installation, choose a player count and use Launch players. SplitPlay counts distinct BlackOps3 game processes with a visible game window and asks Steam to open missing copies sequentially. A new window must appear before it requests another. Cancel launch stops pending requests and leaves existing games running. If Steam or the game allows only one copy, choose One window or Focus game and use the built-in split-screen option in Multiplayer or Zombies. Native split-screen uses one game window, so SplitPlay cannot position each of its players separately.

SplitPlay only uses normal Steam requests. It does not change launch options, edit game files, install mods or force a second copy. Multi-instance support depends on Steam and the game. For several windows, use windowed mode. SplitPlay applies the selected layout only after all requested windows appear. If a resize fails or one window closes, it attempts to restore the remaining windows. Use Restore windows before quitting games so they have their original bounds if they save preferences on exit.

The helper keeps window recovery data in memory for the current session. It can restore window decorations, positions and topmost state if the main app exits unexpectedly. It cannot undo settings a game saves itself or restore a window after the game has closed.

## Shared settings

SplitPlay automatically saves edits to %LOCALAPPDATA%\SplitPlay\settings.json for all games. It remembers player count, layout preset, monitor and region assignments, Cover taskbar and the selected input mode. Each input mode retains its own device choices because native mode uses XInput slots and in-game mode uses Windows controller IDs. Reconnecting an Xbox controller to another XInput slot may require reassignment. Disconnected pads stay listed as offline. The settings file contains no game accounts or running window handles.

The library still opens first. Game windows are detected each session. Apply layout moves them and Restore windows leaves the saved settings intact.

## Audio output

Choose Audio output in each player row or use Set audio for everyone. You can set everyone to the same endpoint, then override individual players. Select Apply layout to activate the choices. Game default leaves the existing audio path alone. SplitPlay saves the choices with your shared setup. Reconnect missing devices or select another output.

Direct means the game is already sending audio to the chosen device. Routed means the Windows audio helper has received and forwarded a game audio packet. Waiting for game audio means there is no active playback session yet. If a device disconnects or you change the Windows mixer during play, reapply the layout. Use Restore windows to stop routing and release the layout.

The helper uses Windows process loopback and stereo playback. It processes sound in memory and does not record to disk, use the microphone or change the system default output. When rerouting, it temporarily reduces the original game session to -120 dB because Windows also mutes the captured signal if the session is muted. The helper restores the previous volume on stop unless you changed it yourself. Do not force quit the helper. If it crashes, check the game volume in Windows Volume Mixer. Adjust playback levels in the game or on the destination device.

Separate audio requires separate game processes. A game with built-in split-screen has one shared audio stream. The current relay supports one active shared-mode audio session per player process on Windows 11. Exclusive audio, protected streams, multiple simultaneous sessions from one process or games playing through a separate audio process may not route. Redirected output adds some latency. A disconnected or unsupported route can fall back to the original device. This is not a privacy mute.

## Controller input

**In-game controller mod** is the default. It leaves input handling to the game. For two players, turn off controller input for the keyboard player. Turn it on in the other game, select the correct pad and enable background input (Out of Focus Input in Controlify). Leave the keyboard player focused. If both instances share settings, use independent profiles or the native mode. Selecting a pad in this mode labels the player and does not change the mod.

**Native pad mapping** reads up to four XInput slots. Turn off all in-game controller handlers and external gamepad-to-keyboard mappings first. Choose each pad in SplitPlay and apply the layout. Key presses, button releases and mouse messages target only the chosen game window. Alt+Tab away from the games to suspend input. Reapply after reassigning devices.

| Pad | Default Windows messages |
| --- | --- |
| Left stick | WASD |
| Right stick | Pointer movement inside the window |
| A / B / X / Y | Space / Shift / Q / E |
| Right / left trigger | Left / right click |
| Left / right stick click | Ctrl / F |
| Start / Back | Escape / Tab |
| D-pad up / down / left / right | 1 / 2 / 3 / 4 |
| Left / right bumper | 5 / 6 |

Native mode cannot hide a physical pad from another application. Some games ignore background key messages or require raw mouse input for camera movement. Use the in-game mode when available for full analog controls and camera movement. The physical keyboard and mouse follow focus.

## Taskbar

Cover taskbar is enabled by default. SplitPlay.Taskbar.exe temporarily hides taskbars overlapping the assigned windows while one game has focus. It restores them on focus loss, layout restore or parent process exit. Keep the helper next to SplitPlay.exe. No Windows preferences or game files are changed.

## Development

Use the .NET 10 SDK and Windows App SDK runtime for local development. Build from the project folder with PowerShell.

```powershell
dotnet publish SplitPlay.csproj -c Release -o bin\App
.\bin\App\SplitPlay.exe
dotnet run --project Tests
```

Development builds do not check for updates. Keep your everyday copy outside the source tree so cleaning the build folders cannot remove it.

Tests use two temporary windows and run on all attached displays. Desktop.cs contains detection, geometry and reversible native placement. MainWindow.xaml.cs manages player selections and live controller identification.

### Publishing

Push source changes to `main`. When ready to publish, increase [release-version.txt](release-version.txt) to a higher three-part version in the same push or a later commit. **Changing that file on main triggers a public release.** You can also edit it directly on GitHub after the source changes have landed.

[GitHub Actions](https://github.com/Bin2hellnbak/SplitPlay/actions/workflows/portable.yml) retrieves the previous full package, builds the installer, ZIP, full package and delta. It compares the reconstructed files against the new build and tests installation, shortcuts, launch, uninstall and settings preservation before publication. The runner uploads the release assets. No manual binary uploads are needed. Keep older releases available for users who skip updates.

## Adding games

Put a 16:9 PNG or JPG in Assets\Games and use its filename for the Thumbnail field. Register a GameProfile in GameCatalog.All with its title, edition, setup notes, input requirements, window and process filters, and an optional launcher shortcut. Verify multiple instances and background controls before listing a game. The catalog, search and shared layout screen use these profiles automatically.

To run navigation checks, publish with -p:NavigationTest=true -o bin\NavTest and run that test executable. It closes after writing navigation.txt in the test output folder.
