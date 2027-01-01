# Source and notices · 原始碼與授權

Roguelite Retry is an independent, unofficial project. No endorsement by IO Interactive, Valve, the SDK authors or the rights holders is implied. The code license does not grant permission to modify a game. See the [007 First Light EULA, sections 3.1(b) and (j)](https://ioi.dk/legal/end-user-licence-agreement/007-first-light-eula/localized/007-first-light-eula-english).

本專案為非官方作品，與遊戲發行商、著作權人及下列開源專案沒有隸屬關係。程式碼授權只適用於本專案，遊戲模組另受 [IOI 使用者授權條款](https://ioi.dk/legal/end-user-licence-agreement/007-first-light-eula/localized/007-first-light-eula-english)規範。

## Source for the Windows build

| Component | Source and license |
| --- | --- |
| Roguelite Retry v3.0.0-beta.1, including the guest named `ZKntSdk.dll` and the optional Windows application | [Project source](https://github.com/29988122/007-first-light-roguelite-retry), [source ZIP](https://github.com/29988122/007-first-light-roguelite-retry/archive/refs/heads/master.zip), [build instructions](BUILD.md) · [GPL-3.0-or-later](LICENSE) |
| MinHook v1.3.4, x64 files compiled into the guest | [Tsuda Kageyu and contributors](https://github.com/TsudaKageyu/minhook/tree/c3fcafdc10146beb5919319d0683e44e3c30d537), [vendored files and original notices](https://github.com/29988122/007-first-light-roguelite-retry/tree/master/third_party/minhook). The runtime package includes `licenses/minhook.txt`. |
| Unmodified ZKntSDK DirectInputProxy loader, `dinput8.dll` | [Orfeas Zafeiris and contributors, exact source and build files](https://github.com/OrfeasZ/ZKntSDK/tree/e4af60005b340b6b36c6fc3d532766b5396de7f8), [upstream build](https://github.com/OrfeasZ/ZKntSDK/actions/runs/37763993759) · GPL-3.0-or-later. See `licenses/ZKntSDK.txt` and the accompanying third-party notices in the package. |

Obtain the corresponding loader sources with their pinned dependencies as follows.

```sh
git clone https://github.com/OrfeasZ/ZKntSDK.git
cd ZKntSDK
git checkout e4af60005b340b6b36c6fc3d532766b5396de7f8
git submodule update --init --recursive
```

See the upstream [Windows build instructions](https://github.com/OrfeasZ/ZKntSDK/blob/e4af60005b340b6b36c6fc3d532766b5396de7f8/README.md) and [DirectInputProxy code](https://github.com/OrfeasZ/ZKntSDK/tree/e4af60005b340b6b36c6fc3d532766b5396de7f8/DirectInputProxy). The package includes the loader only. The guest with the SDK filename is this project's implementation. No full SDK, sample mods, game binaries, Steam DLL, artwork, account data or saves are distributed.

[Manual Save](https://github.com/pfjarschel/firstlight-manualsave) was a design reference for in-game saving. Its code and binaries are not dependencies. The optional manager uses the player's installed Steam library for explicitly requested restores. See [Steam Remote Storage](https://partner.steamgames.com/doc/api/ISteamRemoteStorage).

公開版只附上游載入器，`ZKntSdk.dll` 是此專案自行撰寫的模組。未包含完整版 SDK、範例模組、遊戲主程式、Steam 程式庫、帳號資料或存檔。若要取得對應載入器原始碼與依賴，請依照上方指令操作。
