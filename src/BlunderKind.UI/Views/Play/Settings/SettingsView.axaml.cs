using Avalonia.Controls;

namespace BlunderKind.UI;

public sealed partial class SettingsView : ScrollViewer
{
    private bool? _compact;

    public SettingsView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ArrangeCards(Bounds.Width < 960);
        ArrangeCards(compact: true);
    }

    private void ArrangeCards(bool compact)
    {
        if (_compact == compact)
            return;

        _compact = compact;
        AppearanceLayout.ColumnDefinitions = new(compact ? "*" : "*,228");
        AppearanceLayout.RowDefinitions = new(compact ? "Auto,Auto" : "Auto");
        Grid.SetColumn(AppearancePreview, compact ? 0 : 1);
        Grid.SetRow(AppearanceFields, compact ? 1 : 0);
        SettingsCards.ColumnDefinitions = new(compact ? "*" : "*,*");
        SettingsCards.RowDefinitions = new(compact ? "Auto,Auto,Auto,Auto" : "Auto,Auto");
        Grid.SetColumn(AppearanceSettings, compact ? 0 : 1);
        Grid.SetRow(AppearanceSettings, compact ? 1 : 0);
        Grid.SetRow(BackupSettings, compact ? 2 : 1);
        Grid.SetColumn(IntroductionSettings, compact ? 0 : 1);
        Grid.SetRow(IntroductionSettings, compact ? 3 : 1);
    }

    protected override Type StyleKeyOverride => typeof(ScrollViewer);
}