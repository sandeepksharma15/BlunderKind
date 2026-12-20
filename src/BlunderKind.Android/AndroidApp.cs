using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using BlunderKind.Application;
using BlunderKind.Engine;
using BlunderKind.Persistence;
using BlunderKind.Rules;
using BlunderKind.UI;

[assembly: UsesPermission(global::Android.Manifest.Permission.Internet)]

namespace BlunderKind.Android;

[Application]
public sealed class AndroidApp(nint handle, JniHandleOwnership transfer) : AvaloniaAndroidApplication<App>(handle, transfer)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        string native = ApplicationInfo?.NativeLibraryDir ?? string.Empty;
        IReadOnlyList<ComputerEngine> engines = UciComputerEngines.Discover(
            Path.Combine(native, "libstockfish.so"), Path.Combine(native, "libberserk.so"));
        string root = FilesDir?.AbsolutePath ?? throw new InvalidOperationException("Android storage is unavailable.");
        SqliteChessGameStore store = new(Path.Combine(root, "chess-games.db"));
        Action<string>? playSound = Assets?.List("sounds") is { Length: > 0 } ? new AndroidGameplayAudio(this).Play : null;
        return base.CustomizeAppBuilder(builder)
            .AfterSetup(configured => ((App)configured.Instance!).ConfigureGame(() => new ChessGame(), ChessGame.LoadPosition,
                store, engines, playSound: playSound));
    }
}
