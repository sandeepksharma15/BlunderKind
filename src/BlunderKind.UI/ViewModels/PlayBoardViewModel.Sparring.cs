using BlunderKind.Application;

namespace BlunderKind.UI;

internal sealed partial class PlayBoardViewModel
{
    public bool HasSparringStrength => IsPractice && !IsFinished && _settings.ComputerOpponent
        && _settings.StartingFen is not null && (_settings.ComputerEngineId is null or ComputerEngine.StockfishId)
        && FindEngine(ComputerEngine.StockfishId) is { FindCandidates: not null, FromPosition: not null };

    public bool CanChangeSparringOpponent => HasSparringStrength && IsMatchActionAvailable && PendingMatchDecision is null;

    public void ChangeSparringOpponent(string opponentId)
    {
        if (!CanChangeSparringOpponent || StockfishOpponent.Find(opponentId) is not { } opponent || CheckFlag())
            return;

        if (_settings.OpponentId == opponent.Id && _settings.OpponentVersion == StockfishOpponent.CurrentVersion)
            return;

        PauseTurn();
        _settings = _settings with
        {
            OpponentId = opponent.Id,
            OpponentVersion = StockfishOpponent.CurrentVersion,
            StockfishElo = null,
            CustomOpponent = null
        };
        _engineFailed = false;
        Notice = null;
        _ = PersistAsync();
        RunCurrentTurn();
        Publish();
    }
}
