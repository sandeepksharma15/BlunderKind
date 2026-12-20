# Licensing and distribution

BlunderKind's own code and documentation are available under the [MIT License](../LICENSE). Third-party engines, libraries, puzzle data, and artwork retain their respective terms. The gameplay WAV files still lack recorded redistribution terms and are excluded from the public beta.

## Engine

Stockfish is GPL v3. Before distributing a Stockfish build, record its exact source revision, any changes, network weights, build recipe and artifact hashes. Include the applicable license and notices and provide access to the corresponding source for the shipped binary in a manner allowed by the license. Review Windows process separation and the complete Android packaging or linking design independently. Carry the same review into any future iOS distribution. [Stockfish upstream licensing terms](https://github.com/official-stockfish/Stockfish#terms-of-use)

Berserk 14 is GPL v3 and runs as a separate UCI process. Local engine packages include the engine license and source notice. The companion source archive contains the pinned upstream source, its embedded evaluation network and the Android build recipe. Follow the same corresponding-source distribution requirements as for Stockfish. [Berserk upstream source and license](https://github.com/jhonnold/berserk/tree/14)

## Libraries, data and artwork

- `BlunderKind.Rules` uses Gera.Chess 1.2.0. Include its MIT notice in the release inventory and record its resolved dependencies. [Gera.Chess license](https://github.com/Geras1mleo/Chess/blob/bc2c2b39debb2c647dbd39887ac5dd8ed4d9abf0/LICENSE.md)
- The optional native adjudication library uses CHA-Solver 3.0.0 (MIT). The native build collects the resolved crate licenses and notices, and the hosts package them with the library. Review the generated license inventory for release builds. [CHA-Solver license](https://github.com/miguel-ambrona/chasolver/blob/59fa990fa122a5a06ab1b4b0fa66c17ece082b95/LICENSE)
- The board uses James Clarke’s Tournament Staunton renders under the MIT license. Windows and Android package the notice. [Artwork and license](https://github.com/clarkerubber/Staunton-Pieces/tree/cef2c79445380c5bffec461a80c7c91caf89b3b2)
- See the [chess theme library](ThemeAssets.md) for staged artwork and the local Adobe Stock source records.
- Create a release inventory of direct and transitive dependencies and native binaries, with versions, upstream URLs, terms and notices. Verify the exact package and native payload at release time.
- Record source, author, license, attribution and redistribution or modification conditions for opening data, puzzles, lessons, games, engine weights and optional offline content packs. Apply the same checks to bundled and downloadable packs.
- The bundled Lichess puzzle positions and solutions are released under CC0 1.0. The pinned input, selection and packaged checksum are recorded in the [puzzle pack notes](PuzzlePacks.md).
- The supplied gameplay WAVs have no recorded source or redistribution terms. See the [gameplay audio verification notes](GameplayAudio.md).
- Keep artwork, fonts, sounds, branding and opponent text original or properly licensed. Record provenance and distribution rights rather than relying on availability online. Obtain permission before using real people as identifiable characters where needed.
- Ship required notices with each release and keep corresponding source and attribution records discoverable from distributed artifacts.
