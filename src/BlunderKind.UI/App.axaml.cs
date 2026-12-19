using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.UI;

public sealed partial class App : Avalonia.Application
{
    private PlayBoardViewModel? _play;

    public void ConfigureGame(Func<IChessGame> createGame, Func<string, IChessGame> loadPosition,
        IChessGameStore store, IReadOnlyList<ComputerEngine> engines,
        Func<string, CancellationToken, Task<ComputerEngine>>? registerEngine = null,
        Action<string>? playSound = null,
        Func<string, IProgress<int>, CancellationToken, Task<ComputerEngine>>? installEngine = null,
        IReadOnlyList<string>? downloadableEngines = null)
        => _play = new PlayBoardViewModel(createGame, loadPosition, store, engines, registerEngine, playSound, installEngine, downloadableEngines);

    public void ActivateGame() => _play?.Activate();

    public Task SuspendGameAsync() => _play?.SuspendAsync() ?? Task.CompletedTask;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        PlayBoardViewModel play = _play ?? throw new InvalidOperationException("The host must configure the chess game.");

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            GameWindow window = new();
            window.GameContent.Content = new PlayView(play);
            bool closing = false;
            bool closeRequested = false;
            window.Activated += (_, _) =>
            {
                if (!closeRequested)
                    ActivateGame();
            };
            window.Deactivated += async (_, _) => await SuspendGameAsync();
            window.Closing += async (_, args) =>
            {
                if (closing)
                    return;

                args.Cancel = true;
                if (closeRequested)
                    return;

                closeRequested = true;
                await SuspendGameAsync();
                closing = true;
                Dispatcher.UIThread.Post(window.Close);
            };
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is IActivityApplicationLifetime activity)
        {
            activity.MainViewFactory = () => new PlayView(play);
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = new PlayView(play);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
