using System.Security.Cryptography;
using System.Text;
using GameFlow.Infrastructure.Configuration;
using Serilog;

namespace GameFlow.Infrastructure.Theming;

/// <summary>Installs bundled artwork through staging, retaining earlier copies as backups.</summary>
public static class ThemeBootstrap
{
    public const string BundledThemesFolderName = "themes";
    private static readonly Lock Gate = new();
    private static readonly EnumerationOptions Files = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint
    };

    public static int EnsureBundledThemesInstalled() => EnsureBundledThemesInstalled(
        Path.Combine(AppContext.BaseDirectory, BundledThemesFolderName), AppPaths.ThemesDirectory);

    private sealed record Asset(string RelativePath, Func<Stream> Open);

    /// <summary>Install directly from managed resources without an intermediate extraction tree.</summary>
    public static int InstallEmbedded(System.Reflection.Assembly assembly)
    {
        const string prefix = "GameFlow.Themes/";
        var files = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(name => new Asset(name[prefix.Length..].Replace('\\', '/'),
                () => assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name)));
        return Install(files, AppPaths.ThemesDirectory);
    }

    internal static int EnsureBundledThemesInstalled(string bundleRoot, string userRoot)
    {
        if (!Directory.Exists(bundleRoot)) return 0;
        var files = Directory.EnumerateFiles(bundleRoot, "*", Files)
            .Select(path => new Asset(Path.GetRelativePath(bundleRoot, path).Replace('\\', '/'),
                () => File.OpenRead(path)));
        return Install(files, userRoot);
    }

    private static int Install(IEnumerable<Asset> files, string userRoot)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(userRoot);
            var parent = Directory.GetParent(Path.GetFullPath(userRoot))!.FullName;
            var backups = Path.Combine(parent, "theme-backups");
            var staging = Path.Combine(parent, "theme-staging");
            var installed = 0;
            var groups = files.Where(file => file.RelativePath.Contains('/') &&
                    Path.GetFileName(file.RelativePath) is not (".gitkeep" or ".bundled.stamp"))
                .GroupBy(file => file.RelativePath[..file.RelativePath.IndexOf('/')], StringComparer.Ordinal);
            foreach (var group in groups)
            {
                var name = group.Key;
                var assets = group.Select(file => file with
                { RelativePath = file.RelativePath[(name.Length + 1)..] })
                    .OrderBy(file => file.RelativePath.Replace('/', Path.DirectorySeparatorChar), StringComparer.Ordinal)
                    .ToArray();
                var destination = Child(userRoot, name);
                if (Directory.Exists(destination) && (File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0)
                {
                    Log.Warning("Bundled theme {Name} was not installed over a symbolic link.", name);
                    continue;
                }
                string? backup = null;
                try
                {
                    var stamp = ComputeBundleStamp(assets);
                    var stampPath = Path.Combine(destination, ".bundled.stamp");
                    if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == stamp) { continue; }
                    var stage = Child(staging, name + "-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stage);
                    foreach (var file in assets)
                    {
                        var target = Child(stage, file.RelativePath);
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        using var input = file.Open();
                        using var output = File.Open(target, FileMode.CreateNew, FileAccess.Write);
                        input.CopyTo(output);
                    }
                    File.WriteAllText(Path.Combine(stage, ".bundled.stamp"), stamp);
                    if (Directory.Exists(destination))
                    {
                        Directory.CreateDirectory(backups);
                        backup = Child(backups, name + "-" + Guid.NewGuid().ToString("N"));
                        Directory.Move(destination, backup);
                    }
                    try { Directory.Move(stage, destination); }
                    catch
                    {
                        if (backup is not null && !Directory.Exists(destination)) { Directory.Move(backup, destination); }
                        throw;
                    }
                    installed++;
                }
                catch (Exception exception)
                {
                    Log.Warning(exception, "Could not install bundled theme {Name}. Earlier artwork was retained.", name);
                }
            }
            return installed;
        }
    }

    private static string Child(string root, string relative)
    {
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(prefix, relative));
        if (!path.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        { throw new IOException("Theme path leaves its destination directory."); }
        return path;
    }

    private static string ComputeBundleStamp(IEnumerable<Asset> assets)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in assets)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(file.RelativePath + "\0"));
            using var stream = file.Open();
            hash.AppendData(SHA256.HashData(stream));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
