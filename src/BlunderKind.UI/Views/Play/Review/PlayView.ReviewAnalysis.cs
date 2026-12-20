using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private ReviewMoveAnalysis? AnalysisAt(int ply)
        => _finishedReview?.Analysis is { } moves && ply > 0 && ply <= moves.Length
            ? moves[ply - 1] : null;

    private static string GradeText(ReviewMoveAnalysis analysis) => Translate($"ReviewGrade{analysis.Grade}");

    private static string? ReviewExplanation(ReviewMoveAnalysis? analysis)
    {
        if (analysis is null || analysis.Grade < ReviewMoveGrade.Inaccuracy)
            return null;

        string reason = analysis.Motif switch
        {
            ReviewMotif.AllowedMate => Translate("ReviewAllowsMate"),
            ReviewMotif.MissedMate => Translate("ReviewMissedMate", analysis.BetterNotation),
            ReviewMotif.HangingPiece when analysis.CapturedPiece is char piece && analysis.CaptureSquare is { } square
                => Translate("ReviewHangingPiece", PieceLabel(piece), square),
            _ when analysis.PlayedMateIn is < 0 => Translate("ReviewShortensMate", analysis.BetterNotation),
            _ when analysis.Best.Centipawns >= 60 && analysis.PlayedCentipawns is < 60
                => Translate("ReviewGivesUpAdvantage", analysis.BetterNotation),
            _ when analysis.Best.Centipawns > -60 && analysis.PlayedCentipawns is <= -60
                => Translate("ReviewOpposingAdvantage", analysis.BetterNotation),
            _ => Translate("ReviewWorsensPosition", analysis.BetterNotation)
        };
        return analysis.RefutationNotation.Length == 0 ? reason
            : Translate("ReviewReasonWithLine", reason, string.Join(' ', analysis.RefutationNotation.Take(3)));
    }

    private void RefreshMoveAnalysis(int ply)
    {
        ReviewMoveAnalysis? analysis = _mistakePractice is null && _refutation is null ? AnalysisAt(ply) : null;
        ReviewPage.ReviewGradeBadge.IsVisible = ReviewPage.ReviewShowEvaluation.IsVisible = analysis is not null;
        ReviewPage.ReviewEvaluationPanel.IsVisible = analysis is not null && ReviewPage.ReviewShowEvaluation.IsChecked == true;
        if (analysis is null)
            return;

        ReviewPage.ReviewGradeText.Text = GradeText(analysis);
        if (!ReviewPage.ReviewEvaluationPanel.IsVisible || _finishedReview is not { } review)
            return;

        bool whiteMoved = review.Positions[ply - 1].SideToMove == ChessColor.White;
        int? mate = _reviewIndex >= 0 && _reviewPosition != ReviewPosition.Played ? analysis.Best.MateIn : analysis.PlayedMateIn;
        int? cp = _reviewIndex >= 0 && _reviewPosition != ReviewPosition.Played ? analysis.Best.Centipawns : analysis.PlayedCentipawns;
        ReviewPage.ReviewEvaluationText.Text = FormatEvaluation(new("", cp ?? 0, mate), whiteMoved);
        int whiteScore = (whiteMoved ? 1 : -1) * (mate is { } distance ? Math.Sign(distance) * 800 : Math.Clamp(cp ?? 0, -800, 800));
        ReviewPage.ReviewEvaluationBar.Value = 50 + (whiteScore / 16.0);
    }

    private void RefreshReviewSearchButton()
    {
        ReviewPage.ReviewRetryButton.IsEnabled = _finishedReview is not { Version: GameReview.CurrentVersion } review
            || (int)(ReviewPage.ReviewDepthChoice.Value ?? GameReview.DefaultDepth) != review.Depth;
    }
}
