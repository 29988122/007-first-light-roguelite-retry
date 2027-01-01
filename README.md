# 007 First Light · Roguelite Retry

[繁體中文](README.zh-TW.md) · **English**　|　Windows x64 · Steam **1.4.1.0** · build **27382578** · Public beta

Retry the current **Double or Die** arena from its lounge without restarting the game. Pause during a mission, return to TacSim, and select **Continue Run** at the terminal. The game keeps its usual progress-loss warning.

**[Download the Windows ZIP](https://github.com/29988122/007-first-light-roguelite-retry/raw/refs/heads/master/downloads/RogueliteRetry-v3.0.0-beta.2-win64.zip)**　·　[SHA-256](https://github.com/29988122/007-first-light-roguelite-retry/blob/master/downloads/RogueliteRetry-v3.0.0-beta.2-win64.zip.sha256)　·　[Build from source](BUILD.md)

> [!WARNING]
> This is an unofficial single-player modification. [IO Interactive's EULA, sections 3.1(b) and (j)](https://ioi.dk/legal/end-user-licence-agreement/007-first-light-eula/localized/007-first-light-eula-english) requires express written permission for mods and describes possible account or service restrictions. This project does not claim official approval. Back up your saves outside Steam before using it.

## Install

1. Close the game, leave Steam signed in, and wait for cloud sync. Copy `Steam\userdata\<your account>\3768760\remote` to a separate folder. Keep that copy.
2. Extract the entire ZIP to a folder **outside the game**. Run `RogueliteRetry.exe`. The manager detects the active account and Steam library. Windows may flag this unsigned beta. Review the source and checksum if in doubt.
3. Select **Install** and check the destination. The manager adds `dinput8.dll` and `ZKntSdk.dll` to the game's `Retail` folder. It refuses to overwrite other mods. The full ZKntSDK and other loaders using these filenames conflict with this build.
4. Choose **Play + F8** or start the game from Steam. Before relying on the mod for a valuable run, press **F8** with the manager running and check that protection is active for this launch. If detection fails, stay in the run.

The manager uses .NET Framework 4.8 and follows the Windows display language. Launch with `--en` or `--zh-TW` to override it. No Nexus account or mod manager is required.

## Retry an arena

| Step | In the game |
| --- | --- |
| 1 | During combat, pause and choose **Exit to TacSim**. Confirm the game's warning only after checking protection. |
| 2 | Walk to the terminal and open **Double or Die**. Check the arena number and select **Continue Run**. |
| 3 | Wait for the simulation to be ready, then walk through the entrance. You return to the lounge at the start of that arena. |

**Start Run creates a new run.** A retry resumes what the last lounge checkpoint contains. Your exact combat position, later pickups and choices made after that checkpoint may be lost. You may need to select the current arena's bonus again. The mod cannot reconstruct an already deleted run on its own.

## Startup and game updates

| Feature | What starts it |
| --- | --- |
| Checkpoint protection | Loads automatically with the game while both DLLs are present and compatible. No F8 or launcher is required for a normal retry. |
| F8 window and local backups | Keep `RogueliteRetry.exe` open. **Play + F8** launches the game with the manager available. Starting only from Steam does not launch the companion. |
| Windows startup | No startup entry, scheduled task or background service is installed. |

When the game loads DirectInput, the [ZKntSDK loader](https://github.com/OrfeasZ/ZKntSDK/blob/e4af60005b340b6b36c6fc3d532766b5396de7f8/DirectInputProxy/Src/loader.cpp) loads this project's guest module under the filename `ZKntSdk.dll`. At launch it checks mapped addresses and ten machine-code signatures, then enables all three hooks. Timestamp, image size, checksum and game file hash do not gate protection. It skips the known Double or Die slot 19 clearance requests, preserving the profile entry that enables Continue. Neither the original game executable nor Steam's DLL is edited.

**After an update, assume protection is off until verified.** Files may survive an update while the build check fails. Open the manager and select **Refresh**. Small updates can continue working automatically. If the code moved or hooks failed, wait for a compatible release. Manual save restoration still requires the tested build. If the game will not open, close it and use **Disable**. This renames only the matching pair to `.off` and keeps your saves and archives.

## Optional F8 archive manager

![English archive manager preview with sample data](docs/manager-en.png)

*Example data. The companion is a separate always-on-top window. If F8 is occupied, use the system tray.*

- **Back up now** keeps an extra copy. Automatic archives require the run slot, the player profile and both rotating profile backups to be complete and stable. Copies are kept under `%LOCALAPPDATA%\LobbyRetry\3768760\<account>\History`. There is no automatic pruning. Keep this folder private.
- **Switch copy** is for a verified matching arena and seed. Use it only in the TacSim hub with the briefing closed and saving finished. It changes slot 19 through Steam. The manager cannot verify where the character is standing.
- **Restore set** is for older runs. Close the game, wait for Steam sync, and select an archive. This can roll back unrelated profile progress and sync it to the cloud. It requires an intact current set for a safety copy, verifies the selected archive, and asks before writing. It will not fabricate missing files.
- Closing the window hides it. Select **Quit manager** in the tray to stop backups. The in-game protection remains. The status log is `%LOCALAPPDATA%\LobbyRetry\arena.tsv`. There is no telemetry. Steam may sync restored saves.

## What has been tested

The original local build completed a live combat exit → TacSim → Continue Run → same lounge in one game process. Arena **2/10**, the Vietnam villa, reward **5**, objective and rule matched. Both files in slot 19 were byte-for-byte identical immediately before and after exiting. The game saved again on re-entry.

This portable beta adds per-user paths, bilingual controls and stricter checks. It has passed offline rule, backup, installer and simulated restore tests. The packaged build has not repeated the full live run. **Death, final completion, starting a new run, restoring other runs through the UI and every individual upgrade have not been verified in live play.** No unlimited-retry guarantee.

[Report an issue](https://github.com/29988122/007-first-light-roguelite-retry/issues) with the build, steps and status message. Remove account identifiers, machine paths and save data. [Source and licenses](NOTICE.md) · [GPL-3.0-or-later](LICENSE)
