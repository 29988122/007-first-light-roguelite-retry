# Build and verify · 編譯與驗證

Use Windows x64, PowerShell 7, [Zig 0.14.1](https://ziglang.org/download/), and the C# compiler from Microsoft .NET Framework 4.8. The x64 source subset of [MinHook v1.3.4](https://github.com/TsudaKageyu/minhook/releases/tag/v1.3.4) is in `third_party/minhook` with its license. No game or Steam account is needed for the default offline tests.

在 Windows x64 安裝 PowerShell 7、Zig 0.14.1 和 .NET Framework 4.8。預設離線測試不需要遊戲，也不會讀取正式存檔。以下指令從原始碼倉庫的根目錄執行。

```powershell
pwsh -File .\tools\Build.ps1 -Package
```

The default command reads only the loader and its notices from the published ZIP in `downloads`. It rebuilds the guest and companion from source. To use the original upstream build, supply the exact [ZKntSDK release artifact](https://github.com/OrfeasZ/ZKntSDK/actions/runs/37763993759/artifacts/11543069704) from commit `e4af60005b340b6b36c6fc3d532766b5396de7f8`. GitHub may require sign-in and expires artifacts. A copy of the published package also works as an offline loader source.

預設只從倉庫內的 ZIP 讀取載入器和授權文件，會重新編譯本專案的核心與管理器。也可使用下列任一方式指定上游封包或另一份公開版 ZIP。編譯腳本不會自動下載或安裝任何模組。

```powershell
pwsh -File .\tools\Build.ps1 -SdkZip .\ZKntSdk-0.0.0-e4af600-Release.zip -Package
pwsh -File .\tools\Build.ps1 -FromPackage .\RogueliteRetry-v3.0.0-beta.1-win64.zip -Package
```

Each build gets a fresh directory under `build`. The build verifies the loader hash, compiles the guest, embeds its SHA-256 in the manager, runs the native and managed tests, and draws both UI previews with fake data. `-Package` creates the Windows ZIP and its checksum. Rebuilds may differ because of compiler timestamps and archive metadata.

每次編譯都使用獨立的 `build` 子目錄。腳本核對載入器後編譯核心，將核心校驗碼編入管理器，執行離線測試並產生兩種語言的介面預覽。加上 `-Package` 會輸出 ZIP 與校驗碼。編譯時間和封包時間等資訊會使不同次輸出的校驗碼有差異。

Optional `-CheckLocal` reads Steam registry information, the game manifest, process state and installed file hashes. It does not open a game, load the Steam API, or write saves. It can report an older or custom installation as a mismatch by design.

可選的 `-CheckLocal` 會讀取本機 Steam 登錄資訊、遊戲清單、程序狀態和檔案校驗碼。它不會啟動遊戲、載入 Steam API 或改寫存檔。自訂版本會被判定為不同的安裝。

## Reference SHA-256

| File | SHA-256 |
| --- | --- |
| Steam build 27382578 · `007FirstLight.exe` | `11825F3EF0821C8D527968CAF129C7527C3E6F18C13AABD487DF387678860E9E` |
| Installed `steam_api64.dll` for optional restores | `E082BF5C9F881C822B1540A76B74F9D15E18019A73EBD206A559595BADCB7F65` |
| Upstream SDK artifact | `1DC8F6B18EA3E22A03505D1F2AB7786090F5090B3ED8F6B9DE4D5F8B60C74570` |
| Upstream `Retail/dinput8.dll` | `4232C2BE0D0F3FF610836BD41201AF988D67E828B584ED23AA37EF5C21F4A9BD` |

See [source and license notices](NOTICE.md) for the exact loader sources and dependencies. If the game updates, revalidate the implementation and test with disposable progress before making compatibility claims. Do not remove the version checks.

上游載入器的對應原始碼和依賴請見[來源與授權](NOTICE.md)。遊戲更新後應重新驗證相容性並使用可捨棄的場次測試，請勿移除版本檢查。
