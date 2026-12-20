# Chess theme assets

The asset catalog at `src/BlunderKind.UI/Assets/Themes/catalog.json` uses separate IDs for boards and piece sets, so Settings can combine either independently. Paths in the catalog are relative to `src/BlunderKind.UI/Assets`. Each board has a light and dark square tile. Each piece set has twelve transparent PNGs named `{color}-{piece}.png` for the six standard pieces in white and black.

## Catalogued themes

| Type | Name | Artwork |
| --- | --- | --- |
| Board | Maple and Walnut | Existing generated wood tiles. [Artwork notes](UX.md) |
| Board | Sapphire | Ponor’s empty blue board. The two colors were sampled into PNG tiles. [Source and CC0 dedication](https://commons.wikimedia.org/wiki/File:Chessboard480-sapphire.svg) |
| Board | Olivine | Ponor’s empty olive board. The two colors were sampled into PNG tiles. [Source and CC0 dedication](https://commons.wikimedia.org/wiki/File:Chessboard480-olivine.svg) |
| Board | Parchment and Slate | Original warm parchment and blue-gray textured tiles. |
| Board | Ivory and Plum | Original pale rose and muted plum textured tiles. |
| Board | Satin Walnut | Original satin wood textures with quiet grain on warm maple and walnut squares. |
| Pieces | Tournament Staunton | Existing renders by James Clarke under MIT. [Source and license](https://github.com/clarkerubber/Staunton-Pieces/tree/cef2c79445380c5bffec461a80c7c91caf89b3b2) |
| Pieces | Satin Classic 2D | Ivory and ebony gradients applied to the Classic 2D silhouettes. Source and PNG derivatives are under CC BY-SA 3.0. [Original sprite and license](https://commons.wikimedia.org/wiki/File:Chess_Pieces_Sprite.svg) |
| Pieces | Classic 2D | Jurgen Westerhof’s sprite adapted from Colin M. L. Burnett’s artwork and split into twelve 256 × 256 transparent PNGs. The source SVG and attribution are stored with the derivatives under CC BY-SA 3.0. [Original sprite and license](https://commons.wikimedia.org/wiki/File:Chess_Pieces_Sprite.svg) |
| Pieces | Workshop | Original geometric silhouettes with distinct contrasting outlines for White and Black. |
| Pieces | Sculpted Staunton | ImageGen artwork prepared for BlunderKind, with a darker ivory outline for small previews. |

The app ships six boards and five piece sets. Maple and Walnut with Classic 2D is the default. Settings previews both selections together on a full board and saves one device-wide preference shared by all local profiles. If a saved theme is ever missing from the catalog, the affected selection returns to its default.

## Workshop artwork

The two new board palettes and the Workshop pieces are original BlunderKind raster artwork. Their editable shapes and palette values are in [Make-WorkshopThemes.py](../tools/artwork/Make-WorkshopThemes.py). Run it with Python and Pillow to regenerate the four 160 × 160 board tiles and twelve 256 × 256 transparent piece sprites. The app loads the PNGs offline through the shared catalog.

## Satin Walnut and Sculpted Staunton

Satin Walnut uses two 160 × 160 wood tiles prepared for BlunderKind. Sculpted Staunton uses twelve 256 × 256 transparent sprites with matching ivory and charcoal silhouettes. The ivory outer edge improves separation on light squares in Settings and variation previews. The artwork takes visual inspiration from DreamChess and uses original tiles and generated pieces prepared for BlunderKind. [DreamChess screenshots](https://www.dreamchess.org/screenshots)

## Local Adobe Stock library

The original files, hashes and review images are in the ignored directory `src/BlunderKind.UI/Assets/Themes/Local/AdobeStock`. The project owner supplied these as Adobe Stock Free Collection downloads. The Standard license permits use subject to Adobe’s terms and restricts standalone distribution or extraction. Keep these sources and prototypes local while confirming the asset-specific license record and a suitable delivery method. [Adobe Stock FAQ](https://helpx.adobe.com/stock/web/common-questions/faq.html) · [Adobe Stock license terms](https://stock.adobe.com/license-terms)

| Adobe Stock ID | Artwork | Local preparation |
| --- | --- | --- |
| 1423148056 | Six solid-blue silhouettes with six matching outline pieces | Twelve 256 × 256 transparent prototypes under `PieceSets/azure-outline/Prototype`. The outline row is White and the solid-blue row is Black. |
| 809589870 | Six traditional black silhouettes | Editable original and review image under `References/809589870`. |
| 1801351690 | Six black silhouettes in a different style | Editable original and review image under `References/1801351690`. |
| 534397850 | Four decorative black silhouettes | Editable original and review image under `References/534397850`. The artwork has no pawn or rook. |

## Reference review

- The Pinterest pin’s title identifies PinClipart listing 602740. I used the credited Wikimedia sprite for Classic 2D in place of those reposts. [Pinterest pin](https://in.pinterest.com/pin/290271138500758099/) · [PinClipart listing](https://www.pinclipart.com/downpngs/hRbwim_file-pieces-sprite-wikimedia-chess-pieces-png-clipart/) · [Wikimedia source](https://commons.wikimedia.org/wiki/File:Chess_Pieces_Sprite.svg)
- The Roboflow pages list CC BY 4.0. They provide object-detection datasets, and the inspected sample is a flattened board image containing pieces. The supplied individual chessWinner image could not be opened publicly, so its artwork could not be traced independently. Both are recorded as references. [Chess Project dataset](https://universe.roboflow.com/chess-project/2d-chessboard-and-chess-pieces) · [chessWinner project](https://universe.roboflow.com/chesswinner/2d-chessboard-and-chess-pieces-a9tpy) · [Supplied image](https://universe.roboflow.com/chesswinner/2d-chessboard-and-chess-pieces-a9tpy/images/00kuUMzGTcwKJNNgH3U2?browseQuery=true)
