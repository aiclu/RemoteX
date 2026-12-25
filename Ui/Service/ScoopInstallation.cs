using System;
using System.IO;

namespace _1RM.Service;

internal static class ScoopInstallation
{
    internal static bool IsManaged { get; } = HasMarker(AppContext.BaseDirectory);

    internal static bool HasMarker(string directory) =>
        File.Exists(Path.Combine(directory, "SCOOP_MANAGED"));

    // Resolve Scoop's junction so saved paths never refer to a particular version.
    internal static AppPathHelper ProfilePaths(string installDirectory)
    {
        var link = Path.Combine(installDirectory, "data");
        var target = Directory.ResolveLinkTarget(link, true);
        if (target is not DirectoryInfo { Exists: true })
            throw new DirectoryNotFoundException(link);
        return new AppPathHelper(target.FullName, target.FullName);
    }

    // Scoop replaces the current junction on upgrade. Never infer ownership from a path name.
    internal static string ShortcutTarget => ResolveTarget(Environment.ProcessPath!, IsManaged);

    internal static string WorkingDirectory => IsManaged
        ? Path.GetDirectoryName(ShortcutTarget)!
        : AppContext.BaseDirectory;

    internal static string ResolveTarget(string executable, bool managed)
    {
        if (!managed) return executable;
        var parent = Directory.GetParent(Path.GetDirectoryName(executable)!)?.FullName;
        if (parent == null) return executable;
        var current = Path.Combine(parent, "current");
        var target = Path.Combine(current, Path.GetFileName(executable));
        return HasMarker(current) && File.Exists(target) ? target : executable;
    }

    internal static string DatabasePath(string path, string profileDirectory) =>
        string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path)
            ? path : Path.GetFullPath(path, profileDirectory);

    // The picker may return current\data or a version's data junction. Store its
    // stable target, but never assume an ordinary folder named "data" is persisted.
    internal static string? ResolveSelection(string path, string installDirectory, string profileDirectory,
        Func<string, bool> confirm)
    {
        var root = Directory.GetParent(Path.TrimEndingDirectorySeparator(installDirectory));
        if (root == null) return path;
        var fullPath = Path.GetFullPath(path);
        var relative = Path.GetRelativePath(root.FullName, fullPath);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(@"..\", StringComparison.Ordinal))
            return path;

        var parts = relative.Split(Path.DirectorySeparatorChar, 3);
        if (parts.Length == 3 && parts[1].Equals("data", StringComparison.OrdinalIgnoreCase))
        {
            var link = Path.Combine(root.FullName, parts[0], parts[1]);
            try
            {
                if (Directory.ResolveLinkTarget(link, true) is DirectoryInfo { Exists: true } target &&
                    Path.GetRelativePath(profileDirectory, target.FullName) == ".")
                    return Path.Combine(profileDirectory, parts[2]);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // An inaccessible or missing junction cannot be treated as persistent.
            }
        }
        return confirm(fullPath) ? fullPath : null;
    }
}
