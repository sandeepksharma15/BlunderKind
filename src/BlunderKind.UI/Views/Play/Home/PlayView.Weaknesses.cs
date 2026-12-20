using System.Diagnostics;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using BlunderKind.Application;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private CancellationTokenSource? _loadingWeaknesses;

    private async Task LoadWeaknessesAsync()
    {
        if (Model.Profile is not { } profile)
            return;

        _loadingWeaknesses?.Cancel();
        using CancellationTokenSource loading = new();
        _loadingWeaknesses = loading;
        HomeDestinationPage.WeaknessStatus.Text = Translate("ReviewWeaknessLoading");
        HomeDestinationPage.WeaknessStatus.IsVisible = true;
        HomeDestinationPage.WeaknessEntries.Children.Clear();
        HomeDestinationPage.WeaknessBreakdown.Children.Clear();
        HomeDestinationPage.WeaknessDetails.IsVisible = false;
        try
        {
            IReadOnlyList<ReviewWeakness> items = await Model.ReadReviewWeaknessesAsync(profile.Id, loading.Token);
            if (loading.IsCancellationRequested || Model.Profile?.Id != profile.Id || _homeDestination != "Progress")
                return;

            HomeDestinationPage.WeaknessStatus.Text = Translate(items.Count == 0 ? "ReviewWeaknessEmpty" : "ReviewWeaknessOrder");
            HomeDestinationPage.WeaknessDetails.IsVisible = items.Count > 0;
            foreach (ReviewWeakness item in items.Take(3))
            {
                string title = WeaknessTitle(item.Key);
                StackPanel row = new() { Spacing = 4 };
                TextBlock status = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
                AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
                Button drill = new() { Content = Translate("ReviewWeaknessDrill"), Classes = { "tool" } };
                AutomationProperties.SetName(drill, Translate("ReviewWeaknessDrillNamed", title));
                AutomationProperties.SetAutomationId(drill, $"progress-drill-{item.Key.Phase?.ToString() ?? item.Key.Motif?.ToString()}");
                drill.Click += async (_, _) => await OpenPersonalPuzzlesAsync(drill, status, "Progress", item.Key);
                row.Children.Add(WeaknessDetails(item, title));
                row.Children.Add(drill);
                row.Children.Add(status);
                HomeDestinationPage.WeaknessEntries.Children.Add(new Border { Classes = { "panel" }, Child = row });
            }

            foreach (ReviewWeakness item in items.OrderBy(item => item.Key.Phase is null)
                .ThenBy(item => item.Key.Phase).ThenBy(item => item.Key.Motif))
                HomeDestinationPage.WeaknessBreakdown.Children.Add(WeaknessDetails(item, WeaknessTitle(item.Key)));
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested && Model.Profile?.Id == profile.Id)
                HomeDestinationPage.WeaknessStatus.Text = Translate("ReviewWeaknessLoadFailed");
        }
        finally
        {
            if (_loadingWeaknesses == loading)
                _loadingWeaknesses = null;
        }
    }

    private static TextBlock WeaknessDetails(ReviewWeakness item, string title)
    {
        string count = Translate(item.Count == 1 ? "ReviewWeaknessOneMove" : "ReviewWeaknessMoveCount", item.Count);
        return new()
        {
            TextWrapping = TextWrapping.Wrap,
            Text = item.AverageLoss is double average
                ? Translate("ReviewWeaknessAverage", title, count, average / 100)
                : Translate("ReviewWeaknessCount", title, count)
        };
    }

    private static string WeaknessTitle(ReviewWeaknessKey key) => (key.Phase, key.Motif) switch
    {
        (ReviewGamePhase.Opening, _) => Translate("Opening"),
        (ReviewGamePhase.Middlegame, _) => Translate("ReviewWeaknessMiddlegame"),
        (ReviewGamePhase.Endgame, _) => Translate("ReviewWeaknessEndgame"),
        (_, ReviewMotif.HangingPiece) => Translate("ReviewWeaknessHanging"),
        (_, ReviewMotif.AllowedMate) => Translate("ReviewWeaknessAllowedMate"),
        (_, ReviewMotif.MissedMate) => Translate("ReviewWeaknessMissedMate"),
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };
}
