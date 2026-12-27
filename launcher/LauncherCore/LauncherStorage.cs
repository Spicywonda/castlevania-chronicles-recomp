using System.Text.Json;

namespace ChroniclesLauncher;

public static class LauncherStorage
{
    private sealed record Settings(string? DiscPath);

    public static string? ManagedDirectory =>
        Environment.GetEnvironmentVariable("RECOMPLAUNCHER_DATA") is { Length: > 0 } path && Path.IsPathFullyQualified(path)
            ? Path.GetFullPath(path) : null;

    public static bool Managed => ManagedDirectory != null || Environment.GetEnvironmentVariable("RECOMPLAUNCHER") == "1";

    public static string DataDirectory => ManagedDirectory ?? DefaultDirectory;
    private static string DefaultDirectory => Environment.GetEnvironmentVariable("CHRONICLES_DATA_DIR") is { Length: > 0 } custom
        ? Path.GetFullPath(custom)
        : PortableDirectory(AppContext.BaseDirectory) ?? (OperatingSystem.IsMacOS()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Castlevania Chronicles Recomp")
            : OperatingSystem.IsWindows()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CastlevaniaChroniclesRecomp")
                : Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share"), "castlevania-chronicles-recomp"));

    public static string? PortableDirectory(string installation)
    {
        var root = Updates.InstallationLease.CanonicalRoot(installation);
        var directory = root + ".data";
        return Directory.Exists(directory) ? directory : null;
    }

    public static string? LoadSelectedPath(string dataDirectory)
    {
        try
        {
            var path = Path.Combine(dataDirectory, "launcher.json");
            if (!File.Exists(path)) return null;
            var disc = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))?.DiscPath;
            return string.IsNullOrEmpty(disc) ? null : Path.GetFullPath(disc, dataDirectory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public static void SaveSelectedPath(string dataDirectory, string discPath)
    {
        Directory.CreateDirectory(dataDirectory);
        if (PortableDirectory(AppContext.BaseDirectory) == dataDirectory && Path.IsPathFullyQualified(discPath))
            discPath = Path.GetRelativePath(dataDirectory, discPath);
        var path = Path.Combine(dataDirectory, "launcher.json");
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new Settings(discPath)));
        File.Move(temp, path, overwrite: true);
    }
}
