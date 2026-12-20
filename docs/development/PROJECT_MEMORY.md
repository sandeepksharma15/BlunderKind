# BlunderKind project memory

## Coding preference

The project owner wants code to follow the [coding guidelines](CODING_STYLE.md) and be formatted as they usually write it. Apply the root [`.editorconfig`](../../.editorconfig) and use nearby well-maintained code to resolve style choices the guide leaves open.

## Standard chess rules

The owner accepted a shared `BlunderKind.Rules` project using Gera.Chess 1.2.0 internally, with Stockfish for computer play and analysis. Consider an upstream source fork only when a specific requirement justifies it. [Decision and verification](../decisions/0004-standard-chess-rules.md)

Chess960 wraps the standard board for ordinary moves and applies its own castling rules in the rules project. Save and interchange positions with rook-file castling rights (Shredder-FEN). Encode a castle as king-to-rook in move history and enable `UCI_Chess960` before an engine replays that history.

## UI localization

The shared UI reads the device’s UI culture through .NET resources. Add display strings to the neutral `UiText.resx` catalog and use their keys from `{local:Localized Key}` in XAML or `UiText.Translate` in code. Regional Spanish locales inherit `UiText.es.resx`. Use complete resource formats for sentences with data, and keep routes, automation IDs, artwork keys, chess notation and saved values invariant.

The authored lesson catalog keeps its English text in the training project. Update the corresponding entry in `LessonText.es.resx` whenever you change a lesson title, instruction, question, answer option, or explanation. The presentation layer falls back to the English source when a translation is missing.

## Personal puzzle scheduling

Learn's My Mistakes queue is local to the active profile. A completed review seeds a card when the player's move lost at least 1.80 pawns and the best numerically scored alternative led the next candidate by at least 1.20 pawns. Practice uses the recorded best line for one or three plies. Re-reviewing a game preserves the existing card and its schedule. A clean solve advances the SM-2 interval. The first incorrect attempt or a reveal makes the card due again in ten minutes. Manually saved practice remains available through its existing workflow.

## Review weaknesses

Progress calculates weaknesses from completed, compatible reviews for the active profile on entry. It uses the player's moves graded inaccuracy or worse. Positions with at most ten non-pawn pieces including kings are endgames. Otherwise, moves 1–12 are opening and later moves are middlegame. A move can contribute to a phase and to an engine-supported motif. Numeric loss determines rank and averages use positions with centipawn scores. Drill This filters My Mistakes and shares its schedule. Endgames, hanging pieces and missed mates can use the corresponding authored lessons when there is no matching personal card.

## Review reflection

Reviewing a game directly from the finished board opens Reflect First. The Analyze library also lets players choose this route before opening a saved game. Reflection replays the game locally without engine analysis or a cached grade. Notes belong to a completed game's individual plies and can be saved before running or exporting a review. Game PGN export uses the existing study writer and preserves the recorded result and notes.

## Custom-position sparring

Play's Custom Position screen accepts FEN, endgame presets, or edits to the board. A completed game's review can also start from a displayed game position. Reuse the custom-start validation and the unrated match setup. In Stockfish practice games with a starting FEN, the sparring opponent picker updates the existing game's opponent while preserving its position, move history and clock.

## PGN library

Analyze imports a single PGN game or a file with several games into the existing profile's study collection. Import validates the whole batch before writing it in one transaction. The parser respects top-level PGN results and keeps comments, NAGs and variations with their games. Search covers saved-game opponents or openings and imported PGN headers. Dates and results apply to both lists, and analysis status reflects completed local reviews. Repertoire entries remain available in their existing collections.

## Pre-move Blunder Guard

Blunder Guard is optional and saves with the practice game. In computer practice, it holds the selected move before changing the board or recording a ply. A loss greater than 200 centipawns or a newly allowed forced mate offers a retry or override without showing the engine's reply. If the engine cannot finish the check, the move proceeds. Timed games keep their clock running. The existing post-move alerts and unlimited untimed practice takebacks remain available.

## Board visualization

Appearance stores independent heatmap and hanging-piece toggles, both off by default. Automatic overlays render only in practice. The map counts geometric attacks and defense, including the first occupied square on a sliding ray. It leaves king check to the ordinary check marker. Right-drag arrows are manual, work in every play mode, and clear on the next board position or on right-click.

## Stockfish personalities

The bundled JSON roster retains the existing opponent IDs, portrait mappings, Elo labels and search settings. Practice personalities that favor tactics or aggression can prefer a verified checking move inside their existing score tolerance. Rated games and the explicit Stockfish Elo setting retain their existing selection behavior.

## Settings and Practice board aids

The heatmap and hanging-piece outline are device-wide preferences edited in Chess Coach during Practice. Their overlay remains gated by Practice rules. Settings previews appearance on a full sample board. The optional device-wide default engine preselects an installed engine for fresh computer game setup. Resume, Quick Play, and explicitly recommended or sparring games retain the engines from their own settings.

## Opening repertoire practice

Cards keep their existing position-and-reply keys, so the app honors previously scheduled due dates. New reviews use the same SM-2 intervals as My Mistakes and record first-try accuracy per card. A card can replay the preceding booked opponent move before prompting for the player's reply. Corrections show the saved alternatives and any notes on them. Legacy intervals remain the starting point for cards scheduled before this change.
