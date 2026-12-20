# User experience

The interface is warm, elegant and contemporary. Give the board visual priority. Use original, stylized illustrations to distinguish opponents, and keep the BlunderKind companion separate from the opponents. Its voice is patient, concise and optionally witty. Offer one carefully polished board and piece set first, with a few alternatives as assets become available.

| Destination | Primary task |
| --- | --- |
| Home | Resume a recent game, start playing or choose a suggested exercise |
| Play | Select mode, opponent, color, clock and optional assistance |
| Learn | Find the guided introduction, lessons, tactical puzzles and endgames |
| Analyze | Open the library, review a game or study an editable position |
| Progress | See rating, uncertainty, skills and deeper statistics |

Settings sit outside the five core areas. Keep ordinary controls close to the board and put technical engine options in Advanced.

## Game shell and Home

Home uses the chess-study illustration as a faint window background. On wide windows, the Continue card spans the left column while Play, Saved games, Learn, Analyze, and Progress fill the right. The Continue board places each avatar next to its side, with Resume below. Saved games lists up to five recent unfinished games with their White and Black players and the side to move. Select a row to resume it or browse the full list. On phones, the cards stack with Continue and Play first.

- **Play** starts a fresh standard-position game with the most recent computer opponent, player side, and clock. **Custom game** opens all setup options. Saved games can be reopened separately.
- **Learn** follows the last visited lesson track, resumes at the next exercise, and counts completed lessons for the current profile.
- **Analyze** shows a mistake from the latest game when a matching Stockfish review is saved. The shortcut opens a retry before revealing the better move. For a game without a saved review, the player can request one from Home.
- **Progress** shows wins, draws, and losses against the computer, recent game results, and a profile switch. Blitz, Rapid, and Classical each read **Unrated** until the first eligible game in that category finishes. Home suggests a slightly stronger opponent in the most recently played rated category and keeps the full roster in New Game.

Play opens New Game and the unfinished-game list. Learn groups the guided introduction, skill assessment, and first-game recommendation. Analyze opens the standalone Analysis Board and completed games for review and mistake practice. Progress shows the number of completed games on the active profile. Returning Home from a match pauses the clock and engine search and saves the game.

The Windows title bar draws the game’s name and knight mark with the same brass and forest-green colors as the rest of the shell. It retains window controls and uses Avalonia’s title-bar drag region. The shared styled controls and modal panels also cover New Game, saved games, profiles, promotion, and Settings.

The built-in image generator created the Home artwork in src/BlunderKind.UI/Assets/Home/chess-study.jpg. The prompt called for a landscape, candlelit wizard’s study with a carved chess set on a walnut-and-maple board, a dark green tabletop, amber light and no text. The artwork was exported locally as a 1,200-pixel-wide JPEG.

Windows x64 and the Android 16 phone emulator verified the Home layout, all four destinations, saved games and resuming from Home after restart. Both opened a completed game in Analyze and showed the updated count in Progress. Windows also verified that a narrow window uses the two-column layout.

## First use and return

A new local profile can follow a welcome, try a pawn move on a separate practice board, and choose a starting opponent based on self-reported experience. The recommendation opens the ordinary New Game dialog with the opponent preselected. If Stockfish is unavailable, the flow offers local two-player setup.

**Skip introduction** returns to the screen where the introduction was opened. Completion and skipping are saved for the active profile. Players with game history can continue from Home. **Settings → Replay introduction** opens it again on demand. Home links to the assessment and first-game recommendation through Learn. The **Try the skill assessment** action on the introduction’s first-game step offers three offline positions covering a capture, a knight fork, and mate in one. Players get feedback on the first legal move in each position. An illegal move consumes no attempt. **Skip assessment** returns to the experience-based recommendation. Completed assessments refine the suggested opponent for that setup. The score only guides the opponent recommendation for that introduction session.

Windows x64 verified all three positions, an illegal attempt, skipping the assessment and resuming the recommended game. The Android API 36 emulator verified correct and incorrect answers, the two-out-of-three recommendation and resuming the recommended game in airplane mode.

Windows x64 verified per-profile completion and skipping after a restart. The Android API 36 x86_64 emulator verified skipping, replay, practice, a recommendation and saved game restore in airplane mode. A Windows build without Stockfish verified the local two-player route.

## Match controls

Choose **Practice**, **Unassisted**, or **Rated** under Game rules in New Game. The choice travels with the saved game. Unassisted games are unrated. Unassisted and Rated turn off the coach, legal-move markers, takebacks and swapping sides. Engine-vs-engine games also run without coaching. Rated is available for standard games against built-in Stockfish personalities. The chosen rated clock determines which Elo changes. [Local rating pilot](RatingSystem.md#local-pilot)

Chess Coach sits to the left of the board in wide windows and opens below the board on smaller screens. In Practice, toggle legal-move markers, ask for a quick hint to highlight a piece, or request a specific move from Stockfish with **Advice**. Without Stockfish, Quick hint can still point to a piece with a legal move.

In Practice, turn **Blunder alerts** on in Chess Coach to have Stockfish check human moves in the background. When a move allows a forced mate or significantly worsens the position, an alert names the move below the board. This analysis requires Stockfish, leaves the clock and move flow running, and stops if it takes too long. The switch defaults to off for each new match and is saved with that match. Unassisted and engine-vs-engine matches keep the switch and analysis off.

The bar below the board holds Flip board and the actions available for the current match. Untimed Practice lets local players take back one move, or a player facing Stockfish take back their last turn and any reply. Swap sides exchanges seats with Stockfish in untimed Practice. Local players can agree to a draw, and players can resign in either rule set. Against Stockfish, offer a draw on your turn. The computer declines early offers and considers accepting an even position after both sides have played ten moves. Draw claims remain available under the chess rules. New Game stays in the header.

Windows x64 and the Android 16 x86_64 emulator verified Stockfish hints and advice, takebacks, restoring Unassisted rules after restart, and accepting a local draw. Windows also verified swapping sides and confirming or canceling resignation. Both platforms verified that allowing forced mate produces an alert with Blunder alerts on, that turning the switch off clears it, and that the same move produces no alert in restored Unassisted games.

## Board artwork and startup

The default play screen pairs the flat Classic 2D pieces with maple and walnut textures. In Settings, choose the board and piece set independently, preview the combination and select Save appearance. The choice applies to all local profiles on the device. Shared piece artwork appears on the board, while dragging, in the turn badge and in the promotion picker. Squares keep their accessible names, focus outlines and move and check indicators.

The wizard is visible for a minimum of 2.5 seconds from startup. It remains visible if restoring local data takes longer. Opening Settings pauses the current clock and any engine search. Returning to play resumes the game if it was running before Settings opened.

The built-in image generator produced the bundled wizard portrait and maple and walnut grain. The portrait prompt called for an older, warmhearted chess wizard with a twinkle in his eye, askew brass spectacles, a crooked hat and a toppled ivory pawn. Forest green, walnut and candlelit amber carry the warm visual identity into the opening screen. The texture prompt called for two flat, softly lit material samples with fine grain and no board markings. The assets are in `src/BlunderKind.UI/Assets/Startup` and `src/BlunderKind.UI/Assets/Board`.

<details>
<summary>Generation prompts</summary>

> Use case: illustration-story. Asset type: original square startup portrait for the offline chess app BlunderKind. Create one endearing fictional chess wizard who personifies a blunder with good humor. An older man with lively eyes, a definite subtle magical gold twinkle in one eye, round brass spectacles slightly askew, a crooked soft pointed hat and a short silver beard, holding his own temple as he realizes he just toppled his own ivory pawn. A wry knowing half smile, visibly warm and humble, a single fallen pawn within the bottom third, and a tiny restrained ember of amber magic near the pawn. Rich painterly editorial storybook art for discerning adults, polished contemporary fantasy book cover quality with clean silhouettes and restrained detail. Cozy chess study, deep forest green and petrol cloth, warm walnut, soft candlelit amber, warm ivory. One main character, centered three-quarter or waist-up portrait that crops safely in a square. Face comfortably in the center with readable expression at app startup scale. Keep visual storytelling quiet and instantly legible, warm instead of grand or sinister. No modern interface, no typography, no logos, no watermark, no resemblance to any known fantasy character, no complete chess position needed.

> Use case: photorealistic-natural. Asset type: chessboard surface textures, two separate photographic wood veneers in one SQUARE 1:1 material contact sheet divided exactly at horizontal center into equal upper and lower bands. Upper half: pale warm natural maple, soft beige/honey, very subtle tight horizontal grain. Lower half: medium warm walnut, muted cognac brown, very subtle fine horizontal grain, lighter than dark chocolate so ebony pieces remain visible. Full-bleed each band to all edges with a hard straight horizontal split at center, no margins, no labels, no border, no lighting falloff. True orthographic flat texture scan, matte oil finish, subtle elegant grain, no knots or repeating stripes, no perspective, no chessboard or pieces, no objects, no shadows, no watermarks. Intended to be cropped into two low-contrast game-board material textures.

</details>

The last move is shown with a faded arrow. In Practice, the **Stockfish analysis** checkbox enables a position evaluation and up to three continuations in the sidebar. The two strongest moves also appear as arrows with different weights. The analysis runs separately from the opponent and the clock. The checkbox defaults to off and its state is saved with the Practice match. The top two lines also have miniature boards showing the current position and the evaluation for each line. Arrow **1** marks the candidate move and arrow **2** marks the reply from that same Stockfish continuation when available. Wide screens show both boards together. On a phone, use **Line 1** and **Line 2** to switch between the previews. The mini-boards follow the main board orientation and stay hidden in Unassisted.

Windows and the Android 16 emulator verified distinct scored continuations, updates after a move, and hidden previews after resuming Unassisted. Windows also verified flipped previews and a checkmating candidate with no reply.

The opponent previews include suggested Elo bands for players choosing a difficulty. The bands are guidance and have not been calibrated as opponent ratings.

Windows and the Android 16 emulator verified the Practice checkboxes, scored continuations, move arrows, and the absence of live analysis in Unassisted. Windows verified that Stockfish declines an early draw offer and accepts one in an even position after the opening. Android verified local draw agreement.

In Practice, select a piece and choose **Assess moves** below the board. Stockfish compares the piece's legal destinations with its preferred move. Green **★** marks stronger moves, gold **•** marks playable moves, and coral **!** marks riskier moves. The labels are included in the accessible square names. Choosing another piece or making a move clears the feedback. Windows and the Android 16 emulator marked the g4 move that allowed forced mate and verified that the assessment action stays hidden in Unassisted.

In Settings, **Save appearance** becomes available when the board or piece set differs from the saved appearance. A successful save disables the button. The header includes a back arrow and a Home button, and Replay introduction describes what the tour includes.

## Post-game review

Select **Review game** after a match or choose a completed game from **Home → Analyze**. Existing completed saves with moves are available to their original profile. The first review runs locally with Stockfish after either Practice or Unassisted games. Leaving during analysis cancels the search. A completed review is saved with the game and reopens from local storage, including when Stockfish is unavailable.

Stockfish checks successive positions from the recorded moves. The review keeps up to eight key mistakes from either side, prioritizing newly allowed forced mates, missed forced mates and large evaluation losses. The move timeline shows the entire game in order with an **!** beside each key mistake. Select an ordinary move to see the board after that move or a flagged move to open its review. For each mistake, **Before** and **Played** show the original position and the recorded move. Select **Practice this mistake** to play one legal move from the original position, then choose **Try again** to reset or **Reveal Stockfish move** to see the recommendation. Feedback distinguishes a repeated mistake, an exact match and another legal attempt. The alternative board becomes available after revealing the move. The analysis uses a fixed search depth, so a review with no flagged mistakes reflects the positions Stockfish could evaluate at that depth.

Windows x64 and the Android 16 x86_64 emulator verified opening review after checkmate and again from Analyze after restarting. Both showed that the recorded g4 allowed forced mate and displayed the position after Stockfish's Nc3 alternative.

Windows and the Android 16 emulator verified playing the mistake again, retrying with the recommended move, revealing the alternative, and returning to the finished game.

Choose **Save for later** on a flagged move to add that position to **Home → Learn → Saved practice** for the active profile. Selecting a saved item starts a retry with the answer hidden. Removing a saved item clears it from the practice list.

Windows and the Android 16 emulator verified marked and unmarked timeline moves, reopening the saved review after restarting, and retrying and removing a saved mistake. Windows also reopened the saved review and practice position in a build without Stockfish.

## Pawn endgames

Open **Learn → Pawn endgames** for board exercises on opposition, key squares, passed-pawn races, and rook-pawn defense. The lessons cover both sides of the board and show why a pawn push, king move, or underpromotion changes the result. All 18 accepted moves were checked for their game-theoretic outcome with Syzygy tablebases. [Verification tables](https://github.com/niklasf/python-chess/tree/0ae24c0791c05276a67fa1f54b8170f051168ce3/data/syzygy/regular)

## Puzzle packs

Open **Learn → Puzzle packs** and choose a pack from the list. Play a move on the board. In a multi-move puzzle, the recorded reply appears automatically so you can find the next move. **Show answer** plays out the remaining line. [Puzzle sources and selection](PuzzlePacks.md)

## Game review move grades

Open a completed game in **Analyze → Game review**. The timeline shows a grade wherever Stockfish supplies a usable score. Review compares the move with Stockfish’s preferred move from the mover’s perspective. The strongest engine move is **Best**. Other moves are graded by estimated loss in centipawns, with separate handling for giving up or allowing forced mate. For inaccuracies and worse, select the move to read the reason and see an available legal reply line. **Show evaluation** enables the numerical score and bar. Change **Search depth** and choose **Run review** to redo the analysis.

Choose **Find better moves** inside a review, or enable **Start completed games in Find better moves** in the Analyze library to start without seeing the review first. The mode steps through mistakes and blunders with the evaluation and timeline hidden. Moves within 40 centipawns of the recommendation count as solved. Forced mates use mate scores. On the first miss, look for the motif or strongest reply. The second miss highlights a piece and the third offers to reveal the answer. Solving or choosing **Show solution** shows the engine line and arrow. Continue to the next position when ready.

Choose **Play refutation** on a reviewed mistake to play from the position after the mistake. Stockfish follows the recorded reply while your moves match its line, then searches again if you choose a different move. The panel shows the evaluation when it is your turn. Choose **Reset to move** to replay the position or **Back to review** to leave the sandbox. These branches leave the original game and rating history intact.

Existing saved practice positions still open without Stockfish. Old cached reviews can still be read when the engine is unavailable.

## Standalone Analysis Board

Open **Home → Analyze → Analysis board** to study a position independently of an active match. Select a piece and a legal destination to play a move. Use **Start**, **Previous**, and **Next** to step through the study. At any position, choose a continuation or play a different move to create a branch.

The **Opening explorer** shows continuations from the offline catalog for the current position. Choose a move to add it to the study and see the next replies. The same position can match through different move orders.

Under **Analyze → Opening repertoire**, start a White or Black line. Play your choices and the replies on the board, or select moves in the explorer. A repertoire study starts from the standard position and includes at least one move for your chosen color. Use **Collection** and **Save study** to move an existing entry between the Analysis library and either repertoire. Your profile retains its own studies and branches.

Under **Learn → Repertoire practice**, recall moves from your saved White and Black lines. The exercise accepts any saved reply for that position. A correct first attempt schedules a review after one day, then at progressively longer intervals. A missed or revealed answer becomes due again after ten minutes. Schedule history belongs to the active profile. Changing the saved answers for a position creates a new review.

The **Stockfish analysis** panel evaluates the current study position automatically and shows up to three continuations. Select a line to play its first move in a preview, then use **Previous** and **Next** to step through it. The score stays anchored to the position where Stockfish calculated the line. **Return to position** closes the preview without adding moves. **Add line to study** keeps the full Stockfish continuation as a branch from the position where it was calculated. If the study already has a library entry, the app saves the branch immediately.

Use **Edit position** to place or erase pieces and choose whose turn it is. Applying a valid edit starts a new study with fresh move counters and clears castling and en passant rights. Import a FEN to set those fields explicitly.

Under **Import and export**, paste notation or open a local file. Export to the text box to copy notation or save it as a file. PGN handles one standard chess game and its nested move variations. It preserves header tags, moves, comments, and numeric annotation glyphs. FEN captures the selected position. Enter a **Study name** and choose **Save study** to keep the position and all branches in your local profile. Reopen it from **Home → Analyze → Analysis library** and use the continuation buttons to pick a branch. Studies open at their starting position. Choose **Save study** again after making ordinary board moves or renaming the study. **New study**, importing notation, and applying a position edit start a separate study.

Select a played move on the Analysis Board to edit its annotation. Choose a symbol, enter a note, and select **Apply annotation**. Choose **None** or clear the note to remove it. Applying an annotation updates an existing library entry immediately. In a new study, use **Save study** to retain your annotations in the library. PGN export writes the notes as comments and the move symbols as numeric annotation glyphs. Import accepts both these glyphs and familiar suffixes such as **!** and **?**. [PGN specification](https://www.saremba.de/chessgml/standards/pgn/pgn-complete.htm)

For arrows and square highlights, select a played move and open **Visual annotations**. Choose **Arrow** and select its start and destination, or choose **Highlight** and select a square. Choose Green, Red, Yellow, or Blue. Repeating a mark in the same color removes it. **Clear marks** removes the marks for that move, and **Cancel** discards the draft. **Apply marks** saves the edit immediately for an existing library study. For a new study, apply the marks and then use **Save study**.

Arrows and highlights stay attached to their moves in the library and in PGN export. PGN stores the coordinates in the same colored-arrow and colored-square comment directives used by Lichess. [Lichess PGN examples](https://github.com/lichess-org/lila/issues/11983)

## Board and review

The current play screen offers click, tap, or drag input and a resizable board, with the move history beside it on wider screens and beneath it on phones. The history uses standard algebraic notation. The player can choose all four promotion pieces and claim an eligible draw from the current position. The board shows legal destinations, the previous move, and the king in check. On Windows, arrow keys navigate the board, Enter or Space selects a square, and Escape cancels the selection or closes a prompt.

The New Game screen offers quick time presets and advanced clocks. Against an installed engine, players can choose White, Black, or Random. The board initially faces the chosen side, and the engine opens when the player takes Black. Computer-vs-computer setup offers an available engine for each color. Spectators can pause and resume both play and the clocks. A manually paused match stays paused when reopened. A timed game shows both clocks above the board. The Profile button shows the active player and opens the local profile picker. The saved games list shows the type, time control, and progress of that player's unfinished games. Switching profiles saves the current game and resumes the incoming player's most recent unfinished game, or opens a fresh board.

- Windows uses a resizable board, collapsible analysis or move-list panels, shortcuts and full-screen play. Support mouse or touch drag and select-then-select movement.
- Phone portrait uses a nearly full-width board and compact controls. Landscape and tablets can show adaptive side panels. Validate touch targets in each layout.
- Use restrained move and capture animation, last-move and check cues, optional coordinates and legal-move markers. Keep sounds and haptics configurable.
- Include readable contrast, visible focus and basic keyboard operability. Convey important state with more than color. Give accessible names to controls and coordinate or piece cues to board interaction as it is developed.
- Show review as a move timeline with evaluations, continuations and explanations one level deeper. Mark rating eligibility in setup and when assistance changes it. Keep post-game review separate from live assistance.

## New Game and the match table

New Game puts illustrated Game type and Play mode choices above the match details. On desktop, the opponent card sits beside color, rules and clocks. On phones the same controls stack in one scrollable view. Against computer lists installed UCI engines, and Computer vs computer lists an engine for each color. Against a friend is visible as an unavailable choice.

Choose **Custom** beside the quick clock presets to open a separate editor. The editor lists all presets in minutes-plus-increment notation and labels delay separately. Custom clocks support independent starting time and increment or delay for the human and computer. **Apply clock** returns to the match setup with the chosen settings. **Cancel** returns with the previous clock choice. The per-move thinking limit can also be enabled with equal clocks or in an untimed game. It limits UCI search time. Engine startup and delivery of the move can add overhead. These settings stay with the saved game.

**Classical Tournament** starts both sides at 90 minutes. Each side gets 30 minutes added to its remaining time when it completes its 40th move. A 30-second increment starts on its 41st move. The clock keeps the move count through save and resume. In Rated, this preset uses Classical Elo.

Each side has a panel directly above or below the board with its name, portrait or king symbol, and clock for timed games. The highlighted border follows the side to move. Flipping the board moves both panels with their respective colors. The move record sits beside the board on wide screens and directly below it on phones. It labels each color and highlights the latest move.

The Windows and Android phone checks exercised portrait browsing, style descriptions, timed computer play, the move record, seat placement after flipping the board, and restoration after restart. Windows also exercised custom strength, a custom clock, playing Black, and an untimed Stockfish/Berserk match.

## Illustrated opponents

Choose **Against computer** and select Stockfish to browse 35 illustrated opponents by name, playing style or suggested Elo. Use the arrows to step through the 500–2200 roster in 50-point steps, or search for a specific opponent in the roster. The selected opponent also appears on the play screen and in saved games. **Custom Elo** uses targets supported by the installed Stockfish build in 50-point steps starting at 1400 when available. Personalities use Stockfish to generate candidate moves at different search depths, then BlunderKind chooses among them based on playing style and difficulty. Their Elo values are uncalibrated difficulty estimates. The six original personalities keep their move settings, and older standard Stockfish games resume with their original settings.

## Backup and restore

In **Settings → Backup and restore**, choose **Save backup…** to export your profiles, games, studies, progress, and game settings to a `.bkbackup` file. Move that file to the other device using your usual file-sharing method. On the receiving device, choose **Open backup…**, select the file, and confirm **Replace device data**. Restore uses the snapshot in the file, so save a separate backup of the receiving device first if you want to keep its current data.

## Keyboard board controls

Use **Tab** to enter or leave a board and the arrow keys to move one square in the direction shown on screen. **Space** or **Enter** selects a square when the current board accepts moves. The same keys let you inspect read-only boards in review, lessons, and analysis previews. Square accessibility labels include coordinates and piece names. During a match, the status panel also exposes turn changes and the last move as live text.

## Display language

BlunderKind uses the device’s language preference when it launches. Spanish is available for Home, new-game setup, live match controls and status, and Settings, including appearance choices, engine setup and updates, and backup and restore. Guided introduction, skill assessment, the six authored lesson tracks, licensed puzzle packs, imported FEN challenges, custom mate search, the analysis board, opening repertoire practice, game review, and saved mistake practice also provide Spanish instructions and feedback. English is the fallback for content still awaiting translation. You can resume the same saved games after switching the device language.

## Screen reader verification

On Linux X11, Orca 48.1 read the BlunderKind window title. Arrow-key movement through the board produced square and piece speech after an AT-SPI client enumerated the live board. It was silent before that enumeration. Avalonia 12.2.1 attaches accessibility nodes when clients query them. Its focus handler refreshes only the window’s immediate children when the focused node has yet to be attached. [Avalonia X11 focus handler](https://github.com/AvaloniaUI/Avalonia/blob/f82550b9cd828c89a362de308cf57e433b6f147f/src/Avalonia.FreeDesktop.AtSpi/RootAtSpiNode.cs#L48-L60)

After enumeration, moving the white knight from g1 to f3 produced accessible-name changes for “Black to move” and “Last move. g1 to f3.” Orca spoke the focused squares and accepted the move by keyboard. The turn and last move produced no speech. Avalonia added AT-SPI live-region announcements upstream after the latest stable release available during this check, 12.2.2. [Live-region support](https://github.com/AvaloniaUI/Avalonia/pull/22863)
