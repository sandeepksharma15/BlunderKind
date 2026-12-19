using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlunderKind.Application;
using BlunderKind.Engine;

namespace BlunderKind.Desktop;

internal sealed partial class UciEngineInstaller(string directory)
{
    #region Fields

    private const long _maximumDownloadSize = 250_000_000;
    private static readonly HttpClient _client = new()
    {
        DefaultRequestHeaders = { UserAgent = { new("BlunderKind", "1.0") } }
    };

    private static readonly Package[] _packages =
    [
        new(ComputerEngine.StockfishId, "Stockfish", "official-stockfish/Stockfish", "sf_", Architecture.X64, "stockfish-windows-x86-64-universal"),
        new(ComputerEngine.StockfishId, "Stockfish", "official-stockfish/Stockfish", "sf_", Architecture.Arm64, "stockfish-windows-arm64-universal"),
        new(ComputerEngine.BerserkId, "Berserk", "jhonnold/berserk", "", Architecture.X64, null),
        new(ComputerEngine.LeelaId, "Leela Chess Zero", "LeelaChessZero/lc0", "v", Architecture.X64, "windows-cpu-dnnl")
    ];

    #endregion

    #region Properties

    public IReadOnlyList<string> DownloadableIds => [.. _packages.Where(IsCompatible).Select(package => package.Id)];

    #endregion

    #region Methods

    public IEnumerable<ComputerEngine> Read()
    {
        foreach (Package package in _packages.Where(IsCompatible))
        {
            string? executable = FindInstalled(package);
            if (executable is not null)
                yield return UciComputerEngines.Create(package.Id, package.Name, executable);
        }
    }

    public async Task<ComputerEngine> InstallAsync(string id, IProgress<int> progress, CancellationToken cancellationToken)
    {
        Package package = _packages.Single(item => item.Id == id && IsCompatible(item));
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        CancellationToken token = timeout.Token;
        ReleaseAsset asset = await ReadLatestAssetAsync(package, token).ConfigureAwait(false);
        string root = PackageDirectory(package);
        string installed = Path.Combine(root, asset.ReleaseVersion.ToString());
        string executableName = $"{package.Id}.exe";
        string? current = FindInstalled(package);
        if (current is not null && ParseVersion(Path.GetFileName(Path.GetDirectoryName(current))) is { } currentVersion
            && currentVersion >= asset.ReleaseVersion)
            return UciComputerEngines.Create(package.Id, package.Name, current);

        Directory.CreateDirectory(root);
        string staging = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);

        try
        {
            string executable = Path.Combine(staging, executableName);
            string download = package.ArchiveName is null ? executable : Path.Combine(root, $"{Path.GetFileName(staging)}.zip");
            try
            {
                await DownloadAsync(asset, download, progress, token).ConfigureAwait(false);
                if (package.ArchiveName is not null)
                    await ExtractAsync(package, download, staging, executable, token).ConfigureAwait(false);

                await using (UciEngineProcess engine = await UciEngineProcess.StartAsync(executable, null, null, 1, token).ConfigureAwait(false))
                {
                    string expectedName = package.Id == ComputerEngine.LeelaId ? "Lc0" : package.Name;
                    if (!engine.Name.StartsWith($"{expectedName} ", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The executable reported an unexpected UCI engine name.");

                    await engine.FindMoveAsync([], 2, null, null, token).ConfigureAwait(false);
                }

                token.ThrowIfCancellationRequested();
                if (package.Id == ComputerEngine.LeelaId)
                {
                    await PublishAsync(package, staging, installed, token).ConfigureAwait(false);
                }
                else
                {
                    Directory.CreateDirectory(installed);
                    await PublishAsync(package, executable, Path.Combine(installed, executableName), token).ConfigureAwait(false);
                }
            }
            finally
            {
                if (package.ArchiveName is not null)
                    RemoveStaging(download, isDirectory: false);
            }

            return UciComputerEngines.Create(package.Id, package.Name, FindInstalled(package)
                ?? throw new IOException("The installed engine could not be found."));
        }
        finally
        {
            RemoveStaging(staging, isDirectory: true);
        }
    }

    private static async Task ExtractAsync(Package package, string archivePath, string staging, string executable,
        CancellationToken cancellationToken)
    {
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        if (package.Id != ComputerEngine.LeelaId)
        {
            ZipArchiveEntry entry = archive.GetEntry($"stockfish/{package.ArchiveName}.exe")
                ?? throw new InvalidDataException("The engine archive is missing its Windows executable.");
            await ExtractEntryAsync(entry, executable, cancellationToken).ConfigureAwait(false);
            return;
        }

        long payloadSize = 0;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName;
            if (name != entry.Name || !IsLeelaPackageFile(name))
                continue;

            if (entry.Length > _maximumDownloadSize - payloadSize)
                throw new InvalidDataException("The extracted engine package is too large.");

            await ExtractEntryAsync(entry, Path.Combine(staging, name), cancellationToken).ConfigureAwait(false);
            payloadSize += entry.Length;
        }

        if (!IsInstalled(package, executable))
            throw new InvalidDataException("The Leela package is missing its executable, CPU backend, or default weights.");
    }

    private static async Task ExtractEntryAsync(ZipArchiveEntry entry, string destination, CancellationToken cancellationToken)
    {
        if (entry.Length is <= 0 or > _maximumDownloadSize)
            throw new InvalidDataException("An engine package entry has an invalid size.");

        await using Stream input = entry.Open();
        await using FileStream output = new(destination, FileMode.CreateNew);
        await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsLeelaPackageFile(string name)
        => name is "lc0.exe" or "COPYING" or "DNNL-LICENSE" or "DNNL-THIRD-PARTY-PROGRAMS" or "mimalloc-LICENSE" or "mimalloc-readme.md"
            || LeelaWeights().IsMatch(name) || LeelaLibrary().IsMatch(name);

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]*\.pb\.gz\z", RegexOptions.CultureInvariant)]
    private static partial Regex LeelaWeights();

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]*\.dll\z", RegexOptions.CultureInvariant)]
    private static partial Regex LeelaLibrary();

    private static async Task PublishAsync(Package package, string source, string destination, CancellationToken cancellationToken)
    {
        bool hasCompanionFiles = package.Id == ComputerEngine.LeelaId;
        string executable = hasCompanionFiles ? Path.Combine(destination, $"{package.Id}.exe") : destination;
        for (int attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (hasCompanionFiles)
                    Directory.Move(source, destination);
                else
                    File.Move(source, destination);

                return;
            }
            catch (IOException) when (IsInstalled(package, executable))
            {
                // Another app instance published the same compatible release.
                return;
            }
            catch (IOException error) when (attempt < 5 && (error.HResult & 0xffff) is 32 or 33)
            {
                // Windows can briefly hold the verified executable open after it exits.
                await Task.Delay(200, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static void RemoveStaging(string path, bool isDirectory)
    {
        try
        {
            if (!isDirectory)
                File.Delete(path);
            else if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning(error.Message);
        }
    }

    private static bool IsCompatible(Package package)
        => OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == package.Architecture
            && (package.Id != ComputerEngine.BerserkId || Popcnt.IsSupported);

    private string PackageDirectory(Package package) => Path.Combine(directory, package.Id, package.Architecture.ToString().ToLowerInvariant());

    private string? FindInstalled(Package package)
    {
        string root = PackageDirectory(package);
        if (Directory.Exists(root))
        {
            string? executable = Directory.EnumerateDirectories(root)
                .Select(path => (Path: Path.Combine(path, $"{package.Id}.exe"), Version: ParseVersion(Path.GetFileName(path))))
                .Where(entry => entry.Version is not null && IsInstalled(package, entry.Path))
                .OrderByDescending(entry => entry.Version)
                .Select(entry => entry.Path)
                .FirstOrDefault();
            if (executable is not null)
                return executable;
        }

        string legacy = Path.Combine(directory, package.Id, $"{package.Id}.exe");
        return package is { Id: ComputerEngine.StockfishId, Architecture: Architecture.X64 } && File.Exists(legacy) ? legacy : null;
    }

    private static bool IsInstalled(Package package, string executable)
    {
        if (!File.Exists(executable))
            return false;

        if (package.Id != ComputerEngine.LeelaId)
            return true;

        string root = Path.GetDirectoryName(executable)!;
        return File.Exists(Path.Combine(root, "dnnl.dll"))
            && Directory.EnumerateFiles(root, "*.pb.gz").Any(path => LeelaWeights().IsMatch(Path.GetFileName(path)));
    }

    private static Version? ParseVersion(string? value)
    {
        if (int.TryParse(value, out int major) && major >= 0)
            return new Version(major, 0);

        return Version.TryParse(value, out Version? version) ? version : null;
    }

    private static async Task<ReleaseAsset> ReadLatestAssetAsync(Package package, CancellationToken cancellationToken)
    {
        using Stream response = await _client.GetStreamAsync($"https://api.github.com/repos/{package.Repository}/releases/latest", cancellationToken)
            .ConfigureAwait(false);
        using JsonDocument release = await JsonDocument.ParseAsync(response, cancellationToken: cancellationToken).ConfigureAwait(false);
        JsonElement payload = release.RootElement;
        string tag = payload.GetProperty("tag_name").GetString() ?? "";
        Version? version = tag.StartsWith(package.TagPrefix, StringComparison.Ordinal) ? ParseVersion(tag[package.TagPrefix.Length..]) : null;
        if (version is null || payload.GetProperty("prerelease").GetBoolean() || payload.GetProperty("draft").GetBoolean())
            throw new InvalidDataException("The publisher did not return a supported stable engine release.");

        string fileName = package.Id switch
        {
            ComputerEngine.LeelaId => $"lc0-{tag}-{package.ArchiveName}.zip",
            ComputerEngine.StockfishId => $"{package.ArchiveName}.zip",
            _ => $"berserk-{tag}-x86-64.exe"
        };
        foreach (JsonElement asset in payload.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != fileName)
                continue;

            long size = asset.GetProperty("size").GetInt64();
            string? digest = asset.TryGetProperty("digest", out JsonElement digestProperty) ? digestProperty.GetString() : null;
            if (size is <= 0 or > _maximumDownloadSize || digest is not { Length: 71 } || !digest.StartsWith("sha256:", StringComparison.Ordinal))
                throw new InvalidDataException("The publisher did not provide a valid size and SHA-256 checksum.");

            Uri uri = new($"https://github.com/{package.Repository}/releases/download/{Uri.EscapeDataString(tag)}/{fileName}");
            return new(version, uri, size, Convert.FromHexString(digest[7..]));
        }

        throw new InvalidDataException("The latest release does not include a compatible engine package.");
    }

    private static async Task DownloadAsync(ReleaseAsset asset, string path, IProgress<int> progress, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _client.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using FileStream download = new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        byte[] buffer = new byte[64 * 1024];
        int percent = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) != 0)
        {
            if (download.Position + read > asset.Size)
                throw new InvalidDataException("The engine download is larger than expected.");

            await download.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            int completed = (int)(download.Position * 100 / asset.Size);
            if (completed != percent)
            {
                percent = completed;
                progress.Report(percent);
            }
        }

        download.Position = 0;
        byte[] hash = await SHA256.HashDataAsync(download, cancellationToken).ConfigureAwait(false);
        if (download.Length != asset.Size || !hash.AsSpan().SequenceEqual(asset.Hash))
            throw new InvalidDataException("The engine download did not match the publisher's checksum.");
    }

    #endregion

    private sealed record Package(string Id, string Name, string Repository, string TagPrefix, Architecture Architecture, string? ArchiveName);

    private sealed record ReleaseAsset(Version ReleaseVersion, Uri Url, long Size, byte[] Hash);
}
