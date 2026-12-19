# BlunderKind

BlunderKind is an offline-first chess project for Windows and Android. Both hosts open a shared board for local two-player chess. The product plan covers play, analysis, coaching and training.

## Build and run

Install stable .NET SDK `11.0.101`, which is pinned in `global.json`. To build the full solution, use the .NET Android workload and a compatible Android SDK and JDK.

```powershell
dotnet --version
dotnet workload list
dotnet build BlunderKind.slnx
dotnet test --solution BlunderKind.slnx --no-build
```

Tests cover chess move generation, notation and adjudication, Domain dependency boundaries, and an in-memory SQLite query. They use xUnit.net v3 with Microsoft Testing Platform.

To run Windows directly, with the desktop SDK alone:

```powershell
dotnet run --project src/BlunderKind.Desktop
```

To build the Android debug APK:

```powershell
dotnet build src/BlunderKind.Android/BlunderKind.Android.csproj
```

The signed debug APK is under `src/BlunderKind.Android/bin/Debug/net11.0-android/`. Install it on a chosen emulator or device using `adb -s <serial> install -r <signed-apk>` and open BlunderKind from the launcher. The scaffold uses `org.blunderkind.app` as its development ID.

For the separate iPhone and iPad host, see [iOS build and verification](docs/iOS.md).

Select a piece and then a legal destination, or drag the piece to its destination. On Windows, Tab enters the board, the arrow keys move between squares, and Enter or Space selects a square. Escape clears the selection or closes a prompt. Use **Flip board** to change the view.

**New game** offers untimed play, preset clocks, and custom clocks. Set a custom base time from 1 second to 180 minutes and optionally add up to 120 seconds of Fischer increment or delay per move. Clocks pause in the background and resume in the foreground. Use the **Profile** button to add or select a local player. SQLite saves each game's settings, moves, and clocks under the active profile. Opening the app restores the last selected profile and resumes its most recent unfinished game. **Saved games** shows that profile's other unfinished games. Saves from before profiles were added belong to **Player**.

To play Stockfish on Windows, download it in Settings or use a local executable, then select **Against computer** and **Stockfish** in **New Game**. Choose White, Black, or Random. A random color is chosen once and saved with the game. The desktop host also recognizes `BLUNDERKIND_STOCKFISH` or `stockfish.exe` beside the application.

```powershell
dotnet run --project src/BlunderKind.Desktop -- --stockfish 'C:\path\to\stockfish.exe'
```

In **New game**, choose **Computer vs computer** and select an available engine for White and Black. Local engine packages offer Stockfish 19 and Berserk 14 on Windows x64 and Android. On supported Windows PCs, open **Settings → Chess engines** and choose **Download** or **Get latest** for a compatible engine. The Windows x64 catalog includes Stockfish, Berserk, and Leela Chess Zero. Leela uses the CPU and installs its default neural-network weights and runtime files together. Downloads are verified, stored in the BlunderKind engines folder, and ready to use in New Game offline. Android uses engines included with the APK. Use **Pause match** and **Resume match** to stop and continue both the engine and the clocks. The active profile's save retains both engines and any manual pause across app restarts.

In **Settings → Appearance**, choose any board and piece set independently, then select **Save appearance**. Maple and Walnut with Classic 2D is the default. For build instructions and engine source bundles, see the [local engine packaging guide](docs/EnginePackaging.md). The computer uses a fixed search depth for this milestone.

The [local M1 packaging guide](docs/M1Packaging.md) builds Windows and Android packages containing both engines and their notices.

The [CHA-Solver build guide](docs/ChessAdjudication.md) explains how to include and verify offline adjudication of dead positions and timeout draws.

The optional [Stockfish smoke test](docs/StockfishSmoke.md) exercises engine startup, move search and cancellation on both hosts using separately obtained engine files.

The [rules diagnostic](docs/decisions/0004-standard-chess-rules.md#verification) plays a complete scripted local game on both hosts.

## Project documents

- [Vision](docs/Vision.md), [requirements](docs/Requirements.md) and [UX](docs/UX.md)
- [Architecture](docs/Architecture.md) and [decisions](docs/decisions/README.md)
- [Engine strategy](docs/EngineStrategy.md) and [rating system](docs/RatingSystem.md)
- [Roadmap and verification](docs/Roadmap.md), [backlog](docs/Backlog.md) and [licensing](docs/Licensing.md)

Repository coding guidance lives in [AGENTS.md](AGENTS.md) and the [coding guide](docs/development/CODING_STYLE.md).
