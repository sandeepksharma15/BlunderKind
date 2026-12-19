# Engine strategy

Stockfish is the default computer opponent on Windows and Android and the first engine for analysis. Berserk is available alongside Stockfish for computer-vs-computer matches in engine-enabled packages. Use a UCI boundary so the game session understands chess positions and engine results while the host owns platform packaging and execution.

On Windows, Settings uses a curated GitHub release catalog. It offers Stockfish for x64 and ARM64 and Berserk for x64 with POPCNT. Packages are checked against the official release size and SHA-256 digest, then tested with a UCI search before activation. The per-user root defaults to `%LOCALAPPDATA%\BlunderKind\engines`. Versioned binaries preserve the previous installation during a failed or canceled update. Catalog engines reappear in New Game after relaunch without a network connection. Existing local UCI executables can still be added through Settings.

Android loads engine executables packaged as native libraries in the APK for the device ABI. [Android restricts execution from writable app storage](https://developer.android.com/about/versions/10/behavior-changes-10#execute-permission), so its Settings page reports packaged engine availability and includes a release check.

On iOS, the built-in BlunderKind opponent runs in the app process. It replays move history through the shared chess rules and searches up to three plies using material and central activity. A cancellation token and a short search budget limit each turn. The game session adjudicates the actual match and persists the engine ID.

## Integration and validation

- The M0 diagnostic verified a separate UCI process on Windows x64 and in an Android x64 debug APK. Its asynchronous session handles startup, position commands, depth-limited search and cancellation. It drains the cancelled search's `bestmove` before allowing the next search. See [Stockfish smoke test and packaging blockers](StockfishSmoke.md).
- Expand the session for game integration. Validate recovery after engine failure, app lifecycle handling and release packaging on supported Android hardware.
- Keep play and analysis settings independent. Allow configurable CPU and memory limits, separate budgets, and MultiPV where supported. Use conservative mobile defaults and benchmark battery impact.
- Exercise first launch, handshake, move search, MultiPV parsing, cancellation, background/resume and recovery on both platforms. Validate target ABIs and the exact engine release and packaging obligations before shipment.

## Opponents and coach

Start calibration with Stockfish's skill and strength options and measure actual results. Then evaluate candidate moves using style and skill traits such as line preference, tactical awareness, risk, positional play, endgames and thinking time. Make lower-level errors plausible for the position. Keep a fixed configuration for eligible rated games.

The offline coach should ground claims in board patterns or searched variations. Start with hanging pieces, forks, pins, missed mates and clear development or king-safety errors. Show supporting lines when appropriate. If evidence is weak, offer the evaluation or line without a speculative explanation.

[Stockfish UCI commands](https://official-stockfish.github.io/docs/stockfish-wiki/UCI-%26-Commands.html)

## Human-trained opponents

Maia-3 provides a 5-million-parameter CPU model with a UCI launcher. It can use a local checkpoint, and its commands accept ratings for the side to move and the opponent. Start with a desktop benchmark through the existing UCI boundary and a caller-supplied local installation. The Python runtime includes PyTorch, so the desktop benchmark alone cannot establish a viable mobile package. Review the AGPL-3.0 obligations for the selected code and weights before redistribution. [Maia-3 UCI and models](https://github.com/CSSLab/maia3)

Maia-2 is another benchmark candidate if packaged inference size or distribution terms matter. Its maintainers publish Blitz and Rapid checkpoints under MIT and permit redistribution of converted weights with attribution. Validate the exact artifact and conversion, including output parity and supported native runtimes, before considering in-process inference. [Maia-2 weights and licensing](https://github.com/CSSLab/maia2#license)

Compare human move prediction and error patterns against the existing Stockfish opponents using held-out games in the intended skill bands. Also measure legal-move rate, cold start, move latency, memory, cancellation, and operation with networking disabled after installation. Keep a successful model in practice until match results support a separate, versioned calibration. Its conditioning Elo describes the training input and requires its own evaluation as a playing opponent.
