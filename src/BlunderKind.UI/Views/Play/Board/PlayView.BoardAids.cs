using Avalonia.Input;
using BlunderKind.Application;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private readonly List<AnalysisBoardMark> _candidateArrows = [];
    private IPointer? _candidateArrowPointer;
    private string? _candidateArrowStart;
    private string? _candidateArrowEnd;
    private int _candidateRevision = -1;
    private bool _candidateFlipped;

    private void RefreshCandidateArrows()
    {
        if (_candidateRevision != Model.PositionRevision)
        {
            _candidateRevision = Model.PositionRevision;
            _candidateArrows.Clear();
            IPointer? pointer = _candidateArrowPointer;
            ClearCandidateDrag();
            pointer?.Capture(null);
        }
        else if (_candidateFlipped != Model.IsFlipped)
        {
            DrawCandidateArrows();
        }
    }

    private bool TryBeginCandidateArrow(PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse
            || e.GetCurrentPoint(PlayScroll.Squares).Properties.PointerUpdateKind != PointerUpdateKind.RightButtonPressed)
            return false;

        int square = SquareAt(e.GetPosition(PlayScroll.Squares));
        if (square >= 0 && _dragPointer is null && _candidateArrowPointer is null)
        {
            _candidateArrowPointer = e.Pointer;
            _candidateArrowStart = SquareName(square);
            e.Pointer.Capture(PlayScroll.Squares);
        }

        e.Handled = true;
        return true;
    }

    private bool TryPreviewCandidateArrow(PointerEventArgs e)
    {
        if (_candidateArrowPointer != e.Pointer)
            return false;

        int square = SquareAt(e.GetPosition(PlayScroll.Squares));
        string? end = square >= 0 ? SquareName(square) : null;
        if (end != _candidateArrowEnd)
        {
            _candidateArrowEnd = end;
            DrawCandidateArrows();
        }

        e.Handled = true;
        return true;
    }

    private bool TryFinishCandidateArrow(PointerReleasedEventArgs e)
    {
        if (_candidateArrowPointer != e.Pointer)
            return false;

        if (e.InitialPressMouseButton != MouseButton.Right)
            return true;

        int square = SquareAt(e.GetPosition(PlayScroll.Squares));
        if (square >= 0 && _candidateArrowStart is { } start)
        {
            string end = SquareName(square);
            if (start == end)
                _candidateArrows.Clear();
            else
                ToggleStudyMark(_candidateArrows, new(StudyMarkColor.Yellow, start, end));
        }

        ClearCandidateDrag();
        e.Pointer.Capture(null);
        e.Handled = true;
        return true;
    }

    private void ClearCandidateDrag()
    {
        _candidateArrowPointer = null;
        _candidateArrowStart = _candidateArrowEnd = null;
        DrawCandidateArrows();
    }

    private void DrawCandidateArrows()
    {
        _candidateFlipped = Model.IsFlipped;
        IReadOnlyList<AnalysisBoardMark> visible = _candidateArrowStart is { } start && _candidateArrowEnd is { } end && start != end
            ? [.. _candidateArrows, new(StudyMarkColor.Yellow, start, end)] : [.. _candidateArrows];
        PlayScroll.CandidateArrows.SetStudyMarks(visible, _candidateFlipped);
    }
}
