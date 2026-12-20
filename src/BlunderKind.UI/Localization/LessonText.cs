using System.Resources;
using BlunderKind.Application;
using BlunderKind.Training;

namespace BlunderKind.UI;

internal static class LessonText
{
    private static readonly ResourceManager _resources = new("BlunderKind.UI.Resources.LessonText", typeof(LessonText).Assembly);

    public static string Translate(string english) => _resources.GetString(english) ?? english;

    public static string DescribeOpponent(StockfishOpponent opponent)
        => $"{Translate(opponent.Difficulty)} · {Translate(opponent.Style.ToString())}";

    public static string Prompt(LessonExercise exercise) => exercise switch
    {
        RepertoireExercise repertoire => UiText.Translate("PuzzleSideAndGoal", UiText.SideName(repertoire.SideToMove),
            UiText.Translate("PlayRepertoireMove")),
        ImportedMateExercise imported => UiText.Translate("PuzzleSideAndGoal", UiText.SideName(imported.SideToMove),
            UiText.Translate("FindMateInOne")),
        LessonPuzzle { Source: { } source } puzzle => UiText.Translate("PuzzleSideAndGoal", UiText.SideName(source.SideToMove),
            UiText.Translate(!puzzle.EndsInMate ? "FindTacticalContinuation"
                : puzzle.Line.Count == 1 ? "FindMateInOne" : "FindMateInTwo")),
        _ => Translate(exercise.Prompt)
    };

    public static string Explanation(LessonExercise exercise) => exercise switch
    {
        RepertoireExercise repertoire => string.Join(Environment.NewLine, repertoire.Notes.Prepend(UiText.Translate(
            repertoire.Alternatives.Count > 0 ? "RepertoireSavedMoves" : "RepertoireSavedMove", repertoire.SavedNotation))),
        ImportedMateExercise imported => UiText.Translate("OneMateSolution", imported.Notation),
        LessonPuzzle { Source: { } source } => UiText.Translate("RecordedPuzzleLine", source.Notation, source.Id, source.Rating),
        _ => Translate(exercise.Explanation)
    };
}
