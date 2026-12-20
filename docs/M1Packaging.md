# Local M1 engine packages

The local build packages Stockfish 19 and CHA-Solver 3.0.0 together. Stockfish is a separate UCI executable. CHA-Solver is a native library used by the shared rules. Neither needs a network connection at runtime.

| Package | Contents |
| --- | --- |
| BlunderKind-Windows-x64-local.zip | Self-contained Windows x64 app, upstream Stockfish x64 universal, CHA-Solver and notices |
| BlunderKind-Android-debug.apk | Locally signed, installable APK with the x86_64 and arm64-v8a versions of both components |
| BlunderKind-Android-local.aab | Release configuration App Bundle with the same native payloads, local debug signing and packaging diagnostics |
| Stockfish-19-corresponding-source.zip | Pinned upstream source archive, exact NNUE network, GPL notice and Android rebuild recipe |
| SHA256SUMS.txt and Native-SHA256SUMS.txt | Package and native payload hashes, with native file sizes |

Output is under `artifacts/m1-packaging/packages`, which is ignored by Git. The app packages carry the Stockfish license and source record and the CHA-Solver dependency notices.

The combined Android package requires API 29 or later because the Stockfish executable is built with that NDK API level. The combined manifest requests native-library extraction. Its BundleConfig also keeps native files compressed in generated APKs so bundletool preserves extraction for split installs. Stockfish starts as a child process from the installed native library directory. The ordinary app build has its existing minimum SDK. [Android native-library extraction](https://developer.android.com/guide/topics/manifest/application-element#extractNativeLibs)

## Rebuild on Windows

Build the CHA-Solver libraries as described in [ChessAdjudication](ChessAdjudication.md). Obtain the Windows universal archive and the source archive from the [Stockfish 19 release](https://github.com/official-stockfish/Stockfish/releases/tag/sf_19). The source tag resolves to `edb0d9db6731067ec50ce619ff372b463bc4dd5d`. The recipe uses `nn-1a298aa575a0.nnue`, also available from [Stockfish's network service](https://tests.stockfishchess.org/api/nn/nn-1a298aa575a0.nnue).

In Linux x64 or WSL, run the script with the Linux Android NDK r27c and GNU make. It builds baseline x86-64 and ARMv8 executables in separate source trees and checks every ELF load segment for 16 KB alignment.

```bash
bash tools/packaging/Build-StockfishAndroid.sh \
    /path/to/source.tar.gz /path/to/android-ndk-r27c \
    /path/visible/to/windows/stockfish /path/to/nn-1a298aa575a0.nnue
```

Then run the following in PowerShell with the Windows paths. The packager verifies all three upstream input hashes.

```powershell
./tools/packaging/Build-M1Packages.ps1 `
    -StockfishWindowsArchive 'C:\input\stockfish-windows-x86-64-universal.zip' `
    -StockfishSourceArchive 'C:\input\source.tar.gz' `
    -StockfishNetwork 'C:\input\nn-1a298aa575a0.nnue' `
    -StockfishAndroidRoot 'C:\input\stockfish'
```

## Runtime checks

Extract the Windows ZIP, then run the packaged binaries from that directory.

```powershell
dotnet ./BlunderKind.Desktop.dll --stockfish-smoke ./stockfish.exe
dotnet ./BlunderKind.Desktop.dll --adjudication-smoke
```

For a physical Android device, enable USB debugging, approve the development computer on the device and use the authorized serial from `adb devices -l`. Installation updates an existing app only when Android accepts the signing key.

```powershell
./tools/packaging/Test-AndroidEnginePackage.ps1 -Serial '<device-serial>' `
    -Apk './artifacts/m1-packaging/packages/BlunderKind-Android-debug.apk' -RequirePhysicalArm64
```

The smoke check reports the primary ABI and page size and waits for both components to report success. Stockfish must start, return a move, cancel an active search and return a reply from the same process. CHA-Solver must adjudicate locked boards and one-sided timeouts. For an App Bundle check, use `bundletool build-apks` with the connected serial, local signing key and the Android Build Tools `aapt2` path, then `bundletool install-apks` and run the same script without `-Apk`. [Android bundletool guide](https://developer.android.com/tools/bundletool)

## Verification on 2026-12-07

- Both diagnostics passed from the extracted Windows x64 ZIP.
- Both diagnostics passed from the signed APK and the Release App Bundle splits on Android 16 x86_64 at 4 KB and 16 KB page sizes. The initial Release split overrode native extraction and prevented Stockfish from starting. The combined bundle configuration corrected the split manifest, which now preserves extraction.
- The Release bundle validated in bundletool. The generated ARM64 split contains the ARM64 binaries of both components, and their bytes match the native inventory. Both engine binaries and the packaged app's native ELF load segments meet 16 KB alignment.
- The locally signed debug APK is about 274 MiB. The Release bundle is about 218 MiB. Bundletool reported approximately 109 MiB for the generated ARM64 download and 112 MiB for x86_64. Each Stockfish executable contributes about 96 MiB before compression because it includes its NNUE weights.

## Distribution gates

The [public Android beta](https://github.com/sandeepksharma15/BlunderKind/releases/tag/v0.1.0-beta.1#android-10-and-later) is a Release APK signed with the dedicated BlunderKind Android key. Keep that signing identity for subsequent GitHub APK updates. The beta omits the local packaging diagnostics and gameplay sound clips. Stockfish and Berserk ran offline in the signed beta on an Android 16 x86_64 emulator. Both ARM64 engine binaries passed payload and 16 KB ELF alignment checks. Physical ARM64 runtime and App Bundle split verification remain open. The local diagnostic App Bundle uses development signing. BlunderKind's own code is MIT-licensed. See [Licensing](Licensing.md).
