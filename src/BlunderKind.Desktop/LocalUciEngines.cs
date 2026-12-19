using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BlunderKind.Application;
using BlunderKind.Engine;

namespace BlunderKind.Desktop;

internal sealed class LocalUciEngines(string directory, Func<bool> hasManagedBerserk)
{
    public IReadOnlyList<ComputerEngine> Read()
    {
        if (!Directory.Exists(directory))
            return [];

        List<ComputerEngine> engines = [];
        foreach (string metadata in Directory.EnumerateFiles(directory, "*.json").Order())
        {
            try
            {
                EngineRegistration? engine = JsonSerializer.Deserialize<EngineRegistration>(File.ReadAllText(metadata));
                string id = Path.GetFileNameWithoutExtension(metadata);
                if (engine is not null && !string.IsNullOrWhiteSpace(engine.Name) && File.Exists(engine.Path)
                    && (id == GetId(engine.Name, engine.Path) || id == GetPathId(engine.Path) || id == GetLegacyId(engine)))
                {
                    engines.Add(UciComputerEngines.Create(GetActiveId(id, engine.Path), engine.Name, engine.Path));
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                System.Diagnostics.Debug.WriteLine(error);
            }
        }

        return engines;
    }

    public async Task<ComputerEngine> RegisterAsync(string path, CancellationToken cancellationToken)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path) || (OperatingSystem.IsWindows() && !IsWindowsExecutable(path)))
            throw new InvalidDataException("Choose a local UCI engine executable.");

        string name;
        await using (UciEngineProcess process = await UciEngineProcess.StartAsync(path, null, null, 1, cancellationToken).ConfigureAwait(false))
            name = process.Name.Trim();

        if (name.Length == 0)
            throw new InvalidDataException("The engine did not identify itself.");

        EngineRegistration engine = new(name, path);
        string id = GetActiveId(GetId(name, path), path);
        Directory.CreateDirectory(directory);
        string registration = Path.Combine(directory, $"{id}.json");
        string staging = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            string json = JsonSerializer.Serialize(engine);
            await File.WriteAllTextAsync(staging, json, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(staging, registration, overwrite: true);
        }
        finally
        {
            File.Delete(staging);
        }

        return UciComputerEngines.Create(id, name, path);
    }

    private static string GetId(string name, string path)
    {
        if (name.Equals("Berserk", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Berserk ", StringComparison.OrdinalIgnoreCase))
            return ComputerEngine.BerserkId;

        return GetPathId(path);
    }

    private string GetActiveId(string id, string path)
        => id == ComputerEngine.BerserkId && hasManagedBerserk() ? GetPathId(path) : id;

    private static string GetPathId(string path) => PathId(OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path);

    private static string? GetLegacyId(EngineRegistration engine)
        => !OperatingSystem.IsWindows() && IsWindowsExecutable(engine.Path) ? PathId(engine.Path.ToUpperInvariant()) : null;

    private static bool IsWindowsExecutable(string path)
        => Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase);

    private static string PathId(string path)
        => $"uci-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))}";

    private sealed record EngineRegistration(string Name, string Path);
}
