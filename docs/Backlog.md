# Backlog

## Other planned and deferred work

| Status | Work |
| --- | --- |
| Depends on rating calibration | Ranked custom-position games. The pilot criteria are documented. A calibrated standard-game rating and human results from both sides of the starting positions are required before custom results can count. [Rating design](RatingSystem.md#ranked-custom-positions) |
| Reference needed | Quick Entry. The original backlog names the option but gives no move sequence or application edition. A manual entry or a short demonstration would establish whether it adds a control beyond the existing board input. [Current controls](UX.md#keyboard-board-controls) |
| Platform verification | Build and run the iOS host on macOS with the pinned workload and Xcode. Verify launch, portrait and landscape layout, local and computer gameplay, background clock behavior and SQLite save/resume in Simulator and on a device. |
| Release verification | Complete playback and mute checks on Windows, an Android device, and iOS. The Android emulator confirmed quiet moves, checkmate, and persistent mute. Obtain the WAV source and redistribution terms. [Package and playback checks](GameplayAudio.md) |
| Later | Add more display languages as translations become available. |
| Platform verification | Retest Orca after the Linux accessibility bridge reports focus for controls that have not been inspected and emits live-region announcements. Verify spoken square names, turn changes, and last moves with NVDA, TalkBack, and VoiceOver on installed builds. [Linux findings](UX.md#screen-reader-verification) |
| Pilot proposed | Optional automatic cross-device sync. Validate a player-configured WebDAV collection and concurrent study and progress edits on two devices. File-based transfer is available under Settings. [Sync design](SyncDesign.md) |
| Depends on rating calibration | FIDE reference estimates and additional time-control pools. Gather held-out human results under matched conditions before adding either display. [Calibration criteria](RatingSystem.md#calibration-and-display) |
| Desktop benchmark next | Human-trained opponents. Maia-3 5M passed a standalone Windows CPU and offline UCI smoke test. Measure match behavior and runtime costs against Stockfish and the Maia-2 candidate before an opt-in Practice pilot. [Benchmark design](EngineStrategy.md#human-trained-opponents) |
| Later | Expand the custom personality editor with individual tendencies for attack, risk, positional play, open versus closed positions, and exchanges. The current editor selects an established playing style. |
| Calibration | Measure the 500–2200 roster against reference opponents and human play. Adjust its suggested Elo and move selection based on results. |
| Under consideration | More variants and a 3D board |
| Outside current plan | Online multiplayer, remote AI coaching, mandatory accounts and subscriptions |

PGN/FEN interchange and an editable analysis board are part of the main product plan.

## Completed

- Play refutation (F1.2). Explore the consequences of a reviewed mistake from the same board. Stockfish follows the recorded line while it still applies, then searches again after a different reply. Reset or exit without editing the saved game.

- Find better moves (F1.3). Start a blind review from the completed-game library or step through mistakes from an open review. Near-equivalent moves count, and hints progress from a clue to a highlighted piece. The engine line and arrow appear after a solution or an explicit reveal.

- Game review move grades (F1.1). Stockfish compares two candidates per position and shows move grades, explanations with legal lines, adjustable search depth, and an optional evaluation bar. Older reviews can be regenerated and saved practice remains playable.

- Local Elo pilot and Home recommendation. Eligible standard games count once in the matching Blitz, Rapid, or Classical pool. Home suggests a slightly stronger opponent in the most recently played rated pool and keeps the full roster available. [Rating design](RatingSystem.md#local-pilot)

- Last-move indicator. Settings offers colored origin and destination squares, a directional arrow, faded circles, or the original squares-and-arrow display.
- Board coordinates and turn cue. The live board uses high-contrast rank and file labels and a light or dark corner marker for the side to move. Both follow the board orientation.
- Choose a computer move in Practice. The player can choose one legal reply on the board or release control to the engine. The engine takes subsequent turns as usual.
- Gameplay sounds. Windows and Android use the eight supplied WAV clips and share a saved mute setting. Each move selects one cue, prioritizing mate or draw, then promotion, castling, capture, check, and the side's ordinary move.
- Custom mate puzzles. Learn opens the shared board editor and can prove the shortest forced mate within six moves or a smaller selected limit. It shows a legal mating line and reports when the search budget expires before proof.
- Unrated custom-position games. Set up a board or import FEN in the analysis board, then choose **Play this position** to start a Practice or Unassisted game. Saves, engine play, and review use the selected position.
- Piece movement settings. Choose click, tap, and drag together, click or tap only, or drag only. Keyboard input remains available in all modes. Optional piece slides animate moves entered without dragging.
- Profile avatars. Choose a built-in illustration or import and crop a PNG or JPEG. The local profile saves the selection and shows it in Profiles and beside the player's name and clock. In local two-player games the avatar appears on White's seat.
- First chess lessons. Learn includes five lessons on board orientation, all six pieces, captures, check, and checkmate, with 13 short quizzes and explanations.
- Rules and fundamentals. Learn includes six lessons with 17 questions on special moves, material and defense, pins, forks, discovered attacks, stalemate, notation, opening basics, and tournament play.
- Beginning strategy. Learn includes five lessons and 13 questions on planning, the center, piece development, rook activity, pawn structure, and pawn breaks.
- Tactical drills. Learn includes 23 board positions for undefended captures, forks, checks, pins, escapes, and mate in one, with filters for queen, rook, bishop, and knight.
- Mating and visualization. Practice king and queen, king and rook, and king with two pawns. Three visualization exercises hide the pieces while the player follows sequences of three to five moves, then reveal the final board.
- Material odds games. New game offers pawn, knight, bishop, rook, or queen odds for either side. It previews the missing square and uses the chosen setup for unrated play, engine turns, and saved games.
- Opening-position games. New game offers eight named opening positions with a move preview and the side to move. Play continues from the chosen position as an unrated game, with the opening name preserved in saves.
- FEN challenges. Learn accepts a pasted FEN for an interactive mate-in-one challenge. It checks that the position has a solution, accepts every legal mating move, and can reveal one answer. Two examples cover White and Black to move.
- Chess960. New game accepts a random or numbered starting position from 0 to 959. Local games and compatible UCI engines use Chess960 castling. Saves preserve the position number, and Analysis can exchange games using rook-file castling rights in FEN and PGN. Games are unrated.
- Additional compatible UCI engines. Desktop Settings registers local UCI executables. Choose an engine as your opponent or assign it either color in Computer vs computer. Saved games retain the engine selection.
- iOS host implementation. The separate iPhone and iPad startup project opens the shared Avalonia board for local play and training. It stores profiles and games in Application Support and checkpoints the game when the app becomes inactive. Native platform verification is tracked above.
- Opening explorer. The Analysis board shows catalog continuations offline from the current position, including transpositions. Selecting a move adds it to the study as a variation. The explorer uses the eight named opening lines.
- Opening repertoire. Create White and Black lines from the Analysis library or move a study into either collection. The collections are profile-specific and preserve all variations and annotations.
- Spaced-repetition repertoire practice. Learn quizzes due positions from the active profile’s White and Black collections. It accepts saved alternatives and schedules each position locally.
- Licensed puzzle packs. Learn includes 120 offline CC0 puzzles from Lichess in mate-in-one, mate-in-two, and tactical combination packs. The board plays the recorded replies and accepts any mating move at the final step. [Puzzle sources and selection](PuzzlePacks.md)
- Pawn endgames. Learn includes 14 interactive exercises on opposition, key squares, the rule of the square, rook-pawn defense, promotion choices, and pawn races.
- Additional appearance options. Settings offers Parchment and Slate, Ivory and Plum, and the Workshop piece set. Boards and pieces can be previewed and saved independently. [Artwork sources](ThemeAssets.md)
- Backup and cross-device transfer. Settings exports a portable snapshot of all local profiles, saved games, analysis studies, training progress, and game settings. A restore validates the file and requires confirmation before replacing local data.
- Board accessibility. Tab enters and leaves the board as one stop. Arrow keys move focus through squares on the live, lesson, assessment, analysis, and review boards, including read-only positions. High-contrast focus outlines and plain-language last-move text support non-pointer play.
- Initial localization. Spanish display text covers Home, match setup, live play, and common settings controls. Other system locales use the English resources.
- iOS gameplay audio implementation. The iPhone and iPad host packages the shared WAV cues and uses the saved mute preference. Playback respects silent mode and stops when the app becomes inactive. Native verification is tracked above.
- On-device iOS computer opponent. New Game offers the built-in BlunderKind opponent for standard games, Chess960, and custom positions. It searches locally with a short time and depth budget and resumes from saved move history. Native verification is tracked above.
- Spanish lessons. The six authored tracks in Learn include Spanish instructions, exercises, answer explanations, and navigation. Chess notation and the underlying exercises use the same data in both languages.
- Spanish puzzle packs and mate challenges. Learn presents all 120 licensed puzzles and imported FEN challenges in Spanish. The custom mate solver and its position editor, FEN interchange controls, and validation messages are also translated.
- Spanish guided introduction. The welcome screen, pawn practice, three-position skill assessment, and opponent recommendation are available in Spanish through first game setup.
- Spanish opening repertoire. The library, opening explorer, and White and Black practice prompts use Spanish. Saved study names, PGN, and review schedule data are preserved.
- Spanish analysis board. Annotations, Stockfish evaluations, variations, and PGN validation messages appear in Spanish. PGN exports preserve the note text, marks, and move notation.
- Spanish game review and saved mistake practice. Review results, explanations for flagged moves, and feedback when retrying a move appear in Spanish. Mistakes from custom starting positions show the original move number.
- Spanish settings. Appearance choices, engine installation and update messages, and backup and restore prompts and outcomes are translated.
