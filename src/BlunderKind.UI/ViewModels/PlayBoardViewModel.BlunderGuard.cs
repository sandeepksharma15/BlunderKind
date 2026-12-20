using System.Diagnostics;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Intelligence;

namespace BlunderKind.UI;

internal sealed partial class PlayBoardViewModel
{
    private CancellationTokenSource? _guardSearch;
    private Task _guardJob = Task.CompletedTask;
    private ChessMove? _guardMove;

    public bool CanUseBlunderGuard => IsPractice && _settings.ComputerOpponent && BlunderAnalysis is not null;

    public bool BlunderGuardEnabled => CanUseBlunderGuard && _settings.BlunderGuardEnabled;

    public bool HasPendingGuardMove => _guardMove is not null;

    public bool HasGuardWarning { get; private set; }

    public void SetBlunderGuard(bool enabled)
    {
        if (!CanUseBlunderGuard || _settings.BlunderGuardEnabled == enabled)
            return;

        _settings = _settings with { BlunderGuardEnabled = enabled };
        ClearBlunderGuard();
        _ = PersistAsync();
        Publish();
    }

    public void AcceptGuardMove()
    {
        if (!HasGuardWarning || _guardMove is not { } move)
            return;

        ClearBlunderGuard();
        if (!CheckFlag())
            Play(move);
    }

    public void DeclineGuardMove()
    {
        if (_guardMove is null)
            return;

        ClearBlunderGuard();
        RefreshPracticeAnalysis();
        Publish();
    }

    private void SubmitPlayerMove(ChessMove move)
    {
        if (_guardMove is not null)
            return;

        if (IsComputerTurn || !BlunderGuardEnabled || BlunderAnalysis is not { } analyze)
        {
            Play(move);
            return;
        }

        if (CheckFlag())
            return;

        ClearCoach();
        ClearPracticeAnalysis();
        ClearDestinationAnalysis();
        ClearBlunderAlert();
        _promotionMoves = [];
        _guardMove = move;
        _guardJob = CheckGuardMoveAsync(analyze, move, [.. _played, move.Uci], _guardJob);
        Publish();
    }

    private async Task CheckGuardMoveAsync(FindComputerCandidates analyze, ChessMove move, string[] moves, Task previousJob)
    {
        using CancellationTokenSource search = new();
        _guardSearch = search;
        BlunderAlertKind? result = null;
        try
        {
            await previousJob;
            search.Token.ThrowIfCancellationRequested();
            search.CancelAfter(TimeSpan.FromSeconds(5));
            result = await BlunderAlertEvaluator.EvaluateAsync(analyze, moves, search.Token, minimumLoss: 201);
        }
        catch (OperationCanceledException) when (search.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
        }

        if (_guardSearch != search)
            return;

        _guardSearch = null;
        if (CheckFlag())
            return;

        if (result is not null && !search.IsCancellationRequested)
        {
            HasGuardWarning = true;
            Publish();
        }
        else
        {
            ClearBlunderGuard();
            Play(move);
        }
    }

    private void ClearBlunderGuard()
    {
        CancellationTokenSource? search = _guardSearch;
        _guardSearch = null;
        search?.Cancel();
        _guardMove = null;
        HasGuardWarning = false;
    }
}
