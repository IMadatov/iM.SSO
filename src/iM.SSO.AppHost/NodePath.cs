namespace iM.SSO.AppHost;

/// <summary>
/// Ensures Node/npm from nvm (or similar) are on PATH for Aspire JavaScript hosting.
/// IDEs often launch AppHost without shell-initialized nvm PATH.
/// </summary>
internal static class NodePath
{
    public static void EnsureOnPath()
    {
        if (CommandExists("npm") && CommandExists("node"))
        {
            return;
        }

        var nodeBin = ResolveNodeBinDirectory();
        if (nodeBin is null)
        {
            return;
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        if (path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Any(p => string.Equals(p, nodeBin, StringComparison.Ordinal)))
        {
            return;
        }

        Environment.SetEnvironmentVariable("PATH", nodeBin + Path.PathSeparator + path);
    }

    private static string? ResolveNodeBinDirectory()
    {
        var nvmBin = Environment.GetEnvironmentVariable("NVM_BIN");
        if (!string.IsNullOrWhiteSpace(nvmBin) && File.Exists(Path.Combine(nvmBin, "npm")))
        {
            return nvmBin;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var versionsRoot = Path.Combine(home, ".nvm", "versions", "node");
        if (!Directory.Exists(versionsRoot))
        {
            return null;
        }

        return Directory.EnumerateDirectories(versionsRoot)
            .Select(dir => Path.Combine(dir, "bin"))
            .Where(bin => File.Exists(Path.Combine(bin, "npm")))
            .OrderByDescending(bin => bin, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static bool CommandExists(string name)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate))
            {
                return true;
            }

            if (OperatingSystem.IsWindows() && File.Exists(candidate + ".cmd"))
            {
                return true;
            }
        }

        return false;
    }
}
