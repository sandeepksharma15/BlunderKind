using System.Diagnostics;
using System.Globalization;
using BlunderKind.Application;

namespace BlunderKind.Engine;

public sealed class UciEngineProcess : IAsyncDisposable
{
    private static readonly TimeSpan _startupTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan _searchTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly StreamWriter _input;
    private readonly StreamReader _output;
    private readonly SemaphoreSlim _operation = new(1);
    private bool _disposed;

    private UciEngineProcess(Process process)
    {
        _process = process;
        _input = process.StandardInput;
        _output = process.StandardOutput;
    }

    public string Name { get; private set; } = string.Empty;

    public StockfishEloRange? EloRange { get; private set; }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1068:CancellationToken parameters must come last", Justification = "Preserved for public API compatibility; use the token-last overload for new calls.")]
    public static Task<UciEngineProcess> StartAsync(
        string executablePath,
        CancellationToken cancellationToken = default,
        int? skillLevel = null,
        int? targetElo = null,
        int candidateCount = 1)
        => StartAsync(executablePath, skillLevel, targetElo, candidateCount, cancellationToken);

    public static Task<UciEngineProcess> StartAsync(
        string executablePath,
        int? skillLevel,
        int? targetElo,
        int candidateCount,
        CancellationToken cancellationToken)
        => StartAsync(executablePath, skillLevel, targetElo, candidateCount, chess960: false, cancellationToken);

    internal static async Task<UciEngineProcess> StartAsync(
        string executablePath,
        int? skillLevel,
        int? targetElo,
        int candidateCount,
        bool chess960,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(candidateCount, 1);
        if (skillLevel is < 0 or > 20)
            throw new ArgumentOutOfRangeException(nameof(skillLevel));

        if (skillLevel.HasValue && targetElo.HasValue)
            throw new ArgumentException("Select either a Stockfish skill level or an Elo target.", nameof(targetElo));

        cancellationToken.ThrowIfCancellationRequested();
        executablePath = Path.GetFullPath(executablePath);
        if (!File.Exists(executablePath))
            throw new FileNotFoundException("The UCI engine executable was not found.", executablePath);

        ProcessStartInfo startInfo = new(executablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            WorkingDirectory = OperatingSystem.IsAndroid() ? string.Empty : Path.GetDirectoryName(executablePath)!
        };
        Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("The UCI engine could not be started.");
        UciEngineProcess engine = new(process);

        try
        {
            await engine.InitializeAsync(skillLevel, targetElo, candidateCount, chess960, cancellationToken).ConfigureAwait(false);
            return engine;
        }
        catch
        {
            engine.Kill();
            await engine.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1068:CancellationToken parameters must come last", Justification = "Preserved for public API compatibility; use the token-last overload for new calls.")]
    public Task<string> FindMoveAsync(
        IReadOnlyList<string> moves,
        int? depth,
        CancellationToken cancellationToken = default,
        Action<string>? onSearchInfo = null,
        IReadOnlyList<string>? searchMoves = null)
        => FindMoveAsync(moves, depth, onSearchInfo, searchMoves, cancellationToken);

    public Task<string> FindMoveAsync(
        IReadOnlyList<string> moves,
        int? depth,
        Action<string>? onSearchInfo,
        IReadOnlyList<string>? searchMoves,
        CancellationToken cancellationToken)
        => FindMoveAsync(null, moves, depth, onSearchInfo, searchMoves, cancellationToken);

    internal Task<string> FindMoveAsync(string? fen, IReadOnlyList<string> moves, int? depth,
        Action<string>? onSearchInfo, IReadOnlyList<string>? searchMoves, CancellationToken cancellationToken, TimeSpan? moveTime = null)
    {
        if (fen is not null && (string.IsNullOrWhiteSpace(fen) || fen.IndexOfAny(['\r', '\n']) >= 0))
            throw new ArgumentException("Expected a single FEN position.", nameof(fen));

        string position = fen is null ? "position startpos" : $"position fen {fen}";
        if (moves.Count != 0)
            position += $" moves {string.Join(' ', moves.Select(RequireUciMove))}";

        return SearchAsync(position, depth, onSearchInfo, searchMoves, cancellationToken, moveTime);
    }

    internal Task<string> FindPositionMoveAsync(string fen, int depth, Action<string> onSearchInfo,
        IReadOnlyList<string>? searchMoves, CancellationToken cancellationToken)
        => FindMoveAsync(fen, [], depth, onSearchInfo, searchMoves, cancellationToken);

    private async Task<string> SearchAsync(string position, int? depth, Action<string>? onSearchInfo,
        IReadOnlyList<string>? searchMoves, CancellationToken cancellationToken, TimeSpan? moveTime)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(depth ?? 1);
        string go = depth is int limit ? FormattableString.Invariant($"go depth {limit}")
            : moveTime.HasValue ? "go" : "go infinite";
        if (moveTime is { } maximum)
            go += FormattableString.Invariant($" movetime {(int)maximum.TotalMilliseconds}");

        if (searchMoves is { Count: > 0 })
            go += $" searchmoves {string.Join(' ', searchMoves.Select(RequireUciMove))}";
        await _operation.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            await SendAsync(position).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await SendAsync(go).ConfigureAwait(false);

            Task<string> search = ReadBestMoveAsync(onSearchInfo);
            try
            {
                TimeSpan responseTimeout = moveTime is { } budget ? budget + TimeSpan.FromMilliseconds(150) : _searchTimeout;
                return await search.WaitAsync(responseTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException) when (moveTime is not null)
            {
                string best = await StopSearchAsync(search).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return best;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Continue the same read through bestmove before allowing the next search.
                await StopSearchAsync(search).ConfigureAwait(false);
                throw;
            }
            catch
            {
                Kill();
                throw;
            }
        }
        finally
        {
            _operation.Release();
        }
    }

    private async Task InitializeAsync(int? skillLevel, int? targetElo, int candidateCount, bool chess960, CancellationToken cancellationToken)
    {
        bool supportsSkillLevel = false;
        bool supportsMultiPv = false;
        bool supportsLimitStrength = false;
        bool supportsChess960 = false;
        bool supportsThreads = false;
        bool supportsHash = false;
        StockfishEloRange? advertisedElo = null;
        await SendAsync("uci").ConfigureAwait(false);
        await ReadUntilAsync("uciok", line =>
        {
            if (line.StartsWith("id name ", StringComparison.Ordinal))
                Name = line["id name ".Length..];
            else if (line.StartsWith("option name Skill Level type spin", StringComparison.Ordinal))
                supportsSkillLevel = true;
            else if (line.StartsWith("option name MultiPV type spin ", StringComparison.Ordinal))
                supportsMultiPv = true;
            else if (line.StartsWith("option name UCI_LimitStrength type check ", StringComparison.Ordinal))
                supportsLimitStrength = true;
            else if (line.Equals("option name UCI_Chess960 type check", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("option name UCI_Chess960 type check ", StringComparison.OrdinalIgnoreCase))
                supportsChess960 = true;
            else if (line.StartsWith("option name Threads type spin ", StringComparison.Ordinal))
                supportsThreads = true;
            else if (line.StartsWith("option name Hash type spin ", StringComparison.Ordinal))
                supportsHash = true;
            else if (line.StartsWith("option name UCI_Elo type spin ", StringComparison.Ordinal))
                advertisedElo = ReadEloRange(line);
        }).WaitAsync(_startupTimeout, cancellationToken).ConfigureAwait(false);

        if (Name.Length == 0)
            throw new InvalidDataException("The UCI engine did not report its name.");

        if (chess960)
        {
            if (!supportsChess960)
                throw new NotSupportedException($"{Name} does not advertise Chess960 support.");

            await SendAsync("setoption name UCI_Chess960 value true").ConfigureAwait(false);
        }

        if (supportsThreads)
            await SendAsync("setoption name Threads value 1").ConfigureAwait(false);
        if (supportsHash)
            await SendAsync("setoption name Hash value 16").ConfigureAwait(false);
        if (skillLevel is { } level)
        {
            if (!supportsSkillLevel)
                throw new InvalidDataException("This Stockfish build does not offer a skill level.");

            await SendAsync(FormattableString.Invariant($"setoption name Skill Level value {level}")).ConfigureAwait(false);
        }

        if (candidateCount > 1)
        {
            if (!supportsMultiPv)
                throw new InvalidDataException("This engine does not provide multiple candidate moves.");

            await SendAsync(FormattableString.Invariant($"setoption name MultiPV value {candidateCount}")).ConfigureAwait(false);
        }

        EloRange = supportsLimitStrength ? advertisedElo : null;
        if (targetElo is { } elo)
        {
            if (EloRange?.Contains(elo) != true)
                throw new InvalidDataException("This Stockfish build does not support the selected Elo target.");

            await SendAsync(FormattableString.Invariant($"setoption name UCI_Elo value {elo}")).ConfigureAwait(false);
            await SendAsync("setoption name UCI_LimitStrength value true").ConfigureAwait(false);
        }

        await SendAsync("isready").ConfigureAwait(false);
        await ReadUntilAsync("readyok").WaitAsync(_startupTimeout, cancellationToken).ConfigureAwait(false);
    }

    private static StockfishEloRange? ReadEloRange(string option)
    {
        string[] parts = option.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int min = Array.IndexOf(parts, "min");
        int max = Array.IndexOf(parts, "max");
        return min >= 0 && max >= 0 && min + 1 < parts.Length && max + 1 < parts.Length
            && int.TryParse(parts[min + 1], CultureInfo.InvariantCulture, out int minimum)
            && int.TryParse(parts[max + 1], CultureInfo.InvariantCulture, out int maximum)
            && minimum <= maximum ? new StockfishEloRange(minimum, maximum) : null;
    }

    private async Task ReadUntilAsync(string expected, Action<string>? observe = null)
    {
        while (true)
        {
            string line = await ReadLineAsync().ConfigureAwait(false);
            if (line == expected)
                return;

            observe?.Invoke(line);
        }
    }

    private async Task<string> ReadBestMoveAsync(Action<string>? onSearchInfo)
    {
        while (true)
        {
            string line = await ReadLineAsync().ConfigureAwait(false);
            if (line.StartsWith("bestmove ", StringComparison.Ordinal))
            {
                return line["bestmove ".Length..].Split(' ', 2)[0] switch
                {
                    "0000" or "(none)" => throw new InvalidDataException("The UCI engine returned no move."),
                    string move => RequireUciMove(move)
                };
            }

            if (line.StartsWith("info depth ", StringComparison.Ordinal))
                onSearchInfo?.Invoke(line);
        }
    }

    private static string RequireUciMove(string move)
    {
        if (move.Length is 4 or 5
            && move[0] is >= 'a' and <= 'h' && move[1] is >= '1' and <= '8'
            && move[2] is >= 'a' and <= 'h' && move[3] is >= '1' and <= '8'
            && (move.Length == 4 || move[4] is 'q' or 'r' or 'b' or 'n'))
        {
            return move;
        }

        throw new InvalidDataException($"Invalid UCI move: {move}");
    }

    private async Task<string> StopSearchAsync(Task<string> search)
    {
        try
        {
            await SendAsync("stop").ConfigureAwait(false);
            return await search.WaitAsync(_stopTimeout).ConfigureAwait(false);
        }
        catch
        {
            Kill();
            throw;
        }
    }

    private async Task<string> ReadLineAsync()
    {
        return await _output.ReadLineAsync().ConfigureAwait(false)
            ?? throw new EndOfStreamException("The UCI engine closed its UCI output.");
    }

    private async Task SendAsync(string command)
    {
        await _input.WriteLineAsync(command).ConfigureAwait(false);
        await _input.FlushAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _operation.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
                return;

            _disposed = true;
            try
            {
                if (!_process.HasExited)
                {
                    await SendAsync("quit").ConfigureAwait(false);
                    await _process.WaitForExitAsync().WaitAsync(_stopTimeout).ConfigureAwait(false);
                }
            }
            catch (Exception error) when (error is IOException or TimeoutException)
            {
                Kill();
            }
            finally
            {
                using (_process)
                using (_output)
                {
                    _input.Dispose();
                }
            }
        }
        finally
        {
            _operation.Release();
        }
    }

    private void Kill()
    {
        if (!_process.HasExited)
        {
            try
            {
                _process.Kill();
            }
            catch (InvalidOperationException) when (_process.HasExited)
            {
                // The engine exited between the check and the kill.
            }
        }
    }
}
