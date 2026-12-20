# BlunderKind

BlunderKind is an offline-first chess app for Windows and Android. Play at your own pace, get help during practice, and turn mistakes from your own games into exercises. Games, studies, ratings, and lesson progress are stored locally by profile.

## Play

- Play over the board, challenge an illustrated opponent, or watch two installed UCI engines play each other. Choose White, Black, or Random against the computer.
- Start from the standard position, a named opening, material odds, a custom FEN, or a Chess960 position. Pick a preset clock, adjust the two sides independently, set a computer thinking limit, or play untimed. The Classical Tournament preset adds a second time period after move 40.
- Use Practice for coaching or choose Unassisted. Eligible rated games update local Blitz, Rapid, or Classical Elo. See projected rating changes before the game and the actual change in Performance History.
- Resume your last game from Home, browse other unfinished games, or use Quick Play to reuse your last setup. Local profiles support built-in avatars and imported images.

## Learn and improve

- Work through beginner lessons, quizzes, tactical drills, pawn endgames, and visualization exercises. Start with a skippable introduction or a short skill assessment.
- In Practice, Chess Coach offers hints, blunder alerts, feedback on legal destinations, and a preview of Stockfish's top two lines. Optional heatmaps and outlines show square control and hanging pieces.
- Review a completed game with Stockfish, inspect key mistakes and better moves, then retry positions before revealing the answer. Save mistakes to a personal spaced-repetition queue or practice offline puzzle packs.

## Analyze and personalize

- Edit positions, explore variations, and save named studies. Import or export PGN and FEN, and add move notes, symbols, arrows, and square highlights. Build White and Black opening repertoires and practice due positions.
- Preview the full board in Settings and choose a board and piece set independently. Customize last-move indicators, piece movement, and animation. Play with mouse, touch, or a keyboard.
- On Windows x64, download Stockfish, Berserk, or the CPU version of Leela Chess Zero from **Settings → Chess engines**. Choose a default engine for New Game or register another local UCI engine. Android computer play and Stockfish analysis require an engine-enabled APK.
- Export a local backup to move profiles, games, studies, and progress between devices.

## Download and run

Check [GitHub Releases](https://github.com/sandeepksharma15/BlunderKind/releases) for beta downloads and platform notes. On Windows, extract the portable ZIP to a folder and open `BlunderKind.Desktop.exe`. The ZIP includes the .NET runtime. Install an engine from Settings to use computer play and Stockfish coaching.

The [signed Android beta APK](https://github.com/sandeepksharma15/BlunderKind/releases/tag/v0.1.0-beta.1#android-10-and-later) includes Stockfish and Berserk for ARM64 and x86_64. It requires Android 10 or later. If you used a development build, export a backup in Settings before replacing it. The iPhone and iPad host is tracked separately in the [iOS build and verification guide](docs/iOS.md).

## Build from source

Install the stable .NET SDK pinned in [global.json](global.json). For the full solution, also install the .NET Android workload and its matching Android SDK and JDK. From the repository root, run:

```powershell
dotnet --version
dotnet workload list
dotnet build BlunderKind.slnx
dotnet test --solution BlunderKind.slnx --no-build
```

### Windows

Build and run just the desktop project with the .NET SDK:

```powershell
dotnet run --project src/BlunderKind.Desktop
```

For development with an existing Stockfish executable, launch with `--stockfish`, set `BLUNDERKIND_STOCKFISH`, or place `stockfish.exe` beside the desktop app:

```powershell
dotnet run --project src/BlunderKind.Desktop -- --stockfish 'C:\path\to\stockfish.exe'
```

### Android

Build the debug APK:

```powershell
dotnet build src/BlunderKind.Android/BlunderKind.Android.csproj
```

Find the signed debug APK under `src/BlunderKind.Android/bin/Debug/net11.0-android/`. Run `adb devices -l` to identify the target, then use `adb -s <serial> install -r <signed-apk>`. Open BlunderKind from the launcher. The application ID is `org.blunderkind.app`.

### Optional engine and adjudication packages

- [Engine packaging](docs/EnginePackaging.md) and the [Windows and Android package recipe](docs/M1Packaging.md) cover native engine binaries, source archives, and license notices.
- [Chess adjudication](docs/ChessAdjudication.md) explains the optional CHA-Solver build used for dead-position and timeout-draw proofs.
- The [Stockfish smoke tests](docs/StockfishSmoke.md) cover engine startup, move selection, and cancellation.

## Project documentation

- [Vision](docs/Vision.md), [requirements](docs/Requirements.md), and [UX](docs/UX.md)
- [Architecture](docs/Architecture.md), [decisions](docs/decisions/README.md), and [coding guidance](AGENTS.md)
- [Engine strategy](docs/EngineStrategy.md), [rating system](docs/RatingSystem.md), and [licensing](docs/Licensing.md)
- [Roadmap](docs/Roadmap.md), [backlog](docs/Backlog.md), and the [MIT license](LICENSE)
