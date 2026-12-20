using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using BlunderKind.Application;

namespace BlunderKind.UI;

public sealed class BoardVisionOverlay : Control
{
    private static readonly IBrush _white = Brush.Parse("#404889DE");
    private static readonly IBrush _black = Brush.Parse("#40E6553D");
    private static readonly IBrush _contested = Brush.Parse("#508A4DCE");
    private static readonly Pen _hanging = new(Brush.Parse("#F4F29C35"), 2.2);

    private BoardVision _vision;
    private bool _flipped;

    public void SetVision(BoardVision vision, bool flipped)
    {
        if (_vision == vision && _flipped == flipped)
            return;

        _vision = vision;
        _flipped = flipped;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width / 8;
        double height = Bounds.Height / 8;
        ulong visible = _vision.White | _vision.Black | _vision.Hanging;
        while (visible != 0)
        {
            int square = System.Numerics.BitOperations.TrailingZeroCount(visible);
            ulong bit = 1UL << square;
            visible &= ~bit;
            int display = _flipped ? 63 - square : square;
            Rect tile = new((display % 8) * width, (display / 8) * height, width, height);
            IBrush? fill = ((_vision.White & bit) != 0, (_vision.Black & bit) != 0) switch
            {
                (true, true) => _contested,
                (true, false) => _white,
                (false, true) => _black,
                _ => null
            };
            if (fill is not null)
                context.FillRectangle(fill, tile);
            if ((_vision.Hanging & bit) != 0 && width > 6 && height > 6)
                context.DrawRectangle(null, _hanging, tile.Deflate(3), 4, 4);
        }
    }
}
