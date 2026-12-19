using System.Text.Json;
using BlunderKind.Application;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

internal sealed record EngineRelease(string Name, string Repository, string TagPrefix)
{
    private static readonly HttpClient _client = new()
    {
        BaseAddress = new("https://api.github.com/"),
        Timeout = TimeSpan.FromSeconds(12)
    };

    public static readonly EngineRelease Stockfish = new("Stockfish", "official-stockfish/Stockfish", "sf_");
    public static readonly EngineRelease Berserk = new("Berserk", "jhonnold/berserk", "");
    public static readonly EngineRelease Leela = new("Leela Chess Zero", "LeelaChessZero/lc0", "v");

    public async Task<string> CheckAsync(ComputerEngine? installed, CancellationToken cancellationToken)
    {
        Task<string?> installedName = ReadInstalledNameAsync(installed, cancellationToken);
        string? latest;
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, $"repos/{Repository}/releases/latest");
            request.Headers.UserAgent.ParseAdd("BlunderKind");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken);
            using JsonDocument release = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
            latest = release.RootElement.GetProperty("tag_name").GetString();
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            System.Diagnostics.Trace.TraceWarning(error.Message);
            latest = null;
        }

        string? current = await installedName;
        cancellationToken.ThrowIfCancellationRequested();
        string local = current ?? Translate(installed is null ? "EngineNotInstalled" : "EngineVersionUnavailable", Name);
        if (string.IsNullOrWhiteSpace(latest))
            return Translate("EngineReleaseCheckFailed", local);

        string releaseName = latest.StartsWith(TagPrefix, StringComparison.Ordinal) ? latest[TagPrefix.Length..] : latest;
        string? currentVersion = current?.Split(' ', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1);
        Version? actualVersion = ParseVersion(currentVersion?.TrimStart('v'));
        Version? releaseVersion = ParseVersion(releaseName);
        string message = (actualVersion, releaseVersion) switch
        {
            ({ } actual, { } stable) when actual < stable => "EngineReleaseUpdateAvailable",
            ({ } actual, { } stable) when actual == stable => "EngineReleaseUpToDate",
            _ => "EngineReleaseLatest"
        };
        return Translate(message, local, releaseName);
    }

    private static Version? ParseVersion(string? value)
        => int.TryParse(value, out int major) && major >= 0 ? new Version(major, 0)
            : Version.TryParse(value, out Version? version) ? version : null;

    private static async Task<string?> ReadInstalledNameAsync(ComputerEngine? installed, CancellationToken cancellationToken)
    {
        if (installed?.ReadName is not { } read)
            return null;

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            return await read(timeout.Token);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            System.Diagnostics.Trace.TraceWarning(error.Message);
            return null;
        }
    }
}