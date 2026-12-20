using Avalonia;
using BlunderKind.Application;
using BlunderKind.Engine;
using BlunderKind.Persistence;
using BlunderKind.Rules;
using BlunderKind.UI;

namespace BlunderKind.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--adjudication-smoke"])
            return RunAdjudicationSmoke();

        if (args is ["--rules-smoke"])
            return RunRulesSmoke();

        if (args.Length > 0 && args[0] == "--stockfish-smoke")
            return RunStockfishSmoke(args);

        string? configuredStockfish = args is ["--stockfish", var executable] ? executable
            : Environment.GetEnvironmentVariable("BLUNDERKIND_STOCKFISH");
        string root = Environment.GetEnvironmentVariable("BLUNDERKIND_DATA_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BlunderKind");
        string engineDirectory = Path.Combine(root, "engines");
        UciEngineInstaller installer = new(engineDirectory);
        LocalUciEngines localEngines = new(Path.Combine(engineDirectory, "registered"),
            () => installer.Read().Any(engine => engine.Id == ComputerEngine.BerserkId));
        IReadOnlyList<ComputerEngine> configured = File.Exists(configuredStockfish)
            ? [UciComputerEngines.Create(ComputerEngine.StockfishId, "Stockfish", configuredStockfish)]
            : [];
        IReadOnlyList<ComputerEngine> engines = [.. configured
            .Concat(installer.Read())
            .Concat(localEngines.Read())
            .Concat(UciComputerEngines.Discover(Path.Combine(AppContext.BaseDirectory, "stockfish.exe"), Path.Combine(AppContext.BaseDirectory, "berserk.exe")))
            .DistinctBy(engine => engine.Id)];
        SqliteChessGameStore store = new(Path.Combine(root, "chess-games.db"));
        string[] downloadable = [.. installer.DownloadableIds.Where(id => configured.All(engine => engine.Id != id))];

        Action<string>? playSound = OperatingSystem.IsWindows() && Directory.Exists(Path.Combine(AppContext.BaseDirectory, "sounds"))
            ? WindowsGameplayAudio.Play : null;

        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .AfterSetup(builder => ((App)builder.Instance!).ConfigureGame(() => new ChessGame(), ChessGame.LoadPosition,
                store, engines, localEngines.RegisterAsync, playSound,
                installer.InstallAsync, downloadable))
            .StartWithClassicDesktopLifetime(args);
    }

    private static int RunAdjudicationSmoke()
    {
        try
        {
            Console.WriteLine($"PASS: {LocalChessGameSmoke.VerifyAdjudication(ChessGame.FromFen)}");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static int RunRulesSmoke()
    {
        try
        {
            Console.WriteLine($"PASS: {LocalChessGameSmoke.Verify(new ChessGame())}");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static int RunStockfishSmoke(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: --stockfish-smoke <path-to-stockfish>");
            return 2;
        }

        try
        {
            StockfishSmoke.VerifyAsync(args[1], Console.WriteLine).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
