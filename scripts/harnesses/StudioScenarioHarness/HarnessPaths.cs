using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

internal static partial class StudioScenarioHarness
{
    static string[] commandLineArgs = Array.Empty<string>();

    static string ResolveGameExecutablePath(string[]? args = null)
    {
        var effectiveArgs = args ?? commandLineArgs;
        var fromArg = GetArgValue(effectiveArgs, "--game=");
        if (!string.IsNullOrWhiteSpace(fromArg))
        {
            var full = Path.GetFullPath(fromArg);
            if (!File.Exists(full))
                throw new FileNotFoundException($"Game executable specified via --game was not found: {full}", full);
            return full;
        }

        var fromEnv = Environment.GetEnvironmentVariable("HKTAS_GAME_EXE");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            var full = Path.GetFullPath(fromEnv);
            if (!File.Exists(full))
                throw new FileNotFoundException($"Game executable specified via HKTAS_GAME_EXE was not found: {full}", full);
            return full;
        }

        var managedFromEnv = Environment.GetEnvironmentVariable("HKTAS_MANAGED_DIR");
        if (!string.IsNullOrWhiteSpace(managedFromEnv))
        {
            var exe = DeriveGameExecutableFromManagedDir(managedFromEnv);
            if (exe != null && File.Exists(exe)) return exe;
        }

        var fromProps = TryResolveGameExecutableFromLocalBuildProperties();
        if (fromProps != null && File.Exists(fromProps))
            return fromProps;

        throw new InvalidOperationException(
            "Unable to locate hollow_knight.exe. Pass --game=<path>, set HKTAS_GAME_EXE, or configure HKManagedDir in LocalBuildProperties.props.");
    }

    static string ResolveSaveDirectory(string[]? args = null)
    {
        var effectiveArgs = args ?? commandLineArgs;
        var fromArg = GetArgValue(effectiveArgs, "--save-dir=");
        if (!string.IsNullOrWhiteSpace(fromArg))
            return Path.GetFullPath(fromArg);

        var fromEnv = Environment.GetEnvironmentVariable("HKTAS_SAVE_DIR");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return Path.GetFullPath(fromEnv);

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "LocalLow", "Team Cherry", "Hollow Knight");
    }

    static string? GetArgValue(string[] args, string prefix)
    {
        var match = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal));
        return match == null ? null : match.Substring(prefix.Length);
    }

    static string? TryResolveGameExecutableFromLocalBuildProperties()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            var current = new DirectoryInfo(start);
            while (current != null)
            {
                var propsPath = Path.Combine(current.FullName, "LocalBuildProperties.props");
                if (File.Exists(propsPath))
                {
                    var doc = XDocument.Load(propsPath);
                    var managedDir = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "HKManagedDir")?.Value?.Trim();
                    var exe = DeriveGameExecutableFromManagedDir(managedDir);
                    if (exe != null) return exe;
                }
                if (File.Exists(Path.Combine(current.FullName, "HollowKnightTAS.sln")))
                    break;
                current = current.Parent;
            }
        }
        return null;
    }

    static string? DeriveGameExecutableFromManagedDir(string? managedDir)
    {
        if (string.IsNullOrWhiteSpace(managedDir)) return null;
        var dir = new DirectoryInfo(Path.GetFullPath(managedDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
        var gameDir = dir.Parent?.Parent;
        return gameDir == null ? null : Path.Combine(gameDir.FullName, "hollow_knight.exe");
    }
}
