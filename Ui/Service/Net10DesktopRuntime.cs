using System;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace _1RM.Service;

internal static class Net10DesktopRuntime
{
    private const string DesktopFramework = "Microsoft.WindowsDesktop.App";
    private const string CoreFramework = "Microsoft.NETCore.App";

    internal static bool IsX64Available(string? dotnetRoot = null)
    {
        try
        {
            var root = dotnetRoot ?? GetX64DotnetRoot();
            var desktop = Path.Combine(root, "shared", DesktopFramework);
            var core = Path.Combine(root, "shared", CoreFramework);
            var desktopVersion = FindLatestNet10Version(desktop);
            var coreVersion = FindLatestNet10Version(core);

            // The desktop framework requires at least the same patch of the core framework.
            if (desktopVersion == null || coreVersion == null || coreVersion < desktopVersion)
                return false;

            var desktopPath = Path.Combine(desktop, desktopVersion.ToString());
            var corePath = Path.Combine(core, coreVersion.ToString());
            var hosts = Path.Combine(root, "host", "fxr");
            return File.Exists(Path.Combine(desktopPath, DesktopFramework + ".deps.json"))
                && File.Exists(Path.Combine(corePath, CoreFramework + ".deps.json"))
                && IsX64Image(Path.Combine(desktopPath, "wpfgfx_cor3.dll"))
                && IsX64Image(Path.Combine(corePath, "coreclr.dll"))
                && Directory.Exists(hosts)
                && Directory.EnumerateDirectories(hosts)
                    .Any(host => IsX64Image(Path.Combine(host, "hostfxr.dll")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
                                   or BadImageFormatException or ArgumentException)
        {
            return false;
        }
    }

    private static string GetX64DotnetRoot()
    {
        var x64Root = Environment.GetEnvironmentVariable("DOTNET_ROOT_X64");
        if (Directory.Exists(x64Root))
            return x64Root!;

        var sharedRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (Directory.Exists(sharedRoot))
            return sharedRoot!;

        // The Windows apphost reads the x64 install registration from the 32-bit registry view.
        using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var installed = localMachine.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64");
        if (installed?.GetValue("InstallLocation") is string { Length: > 0 } registeredRoot)
            return registeredRoot;

        var programFiles = Environment.GetEnvironmentVariable("ProgramW6432")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var defaultRoot = Path.Combine(programFiles, "dotnet");
        return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? Path.Combine(defaultRoot, "x64") : defaultRoot;
    }

    private static Version? FindLatestNet10Version(string framework)
    {
        if (!Directory.Exists(framework))
            return null;

        return Directory.EnumerateDirectories(framework)
            .Select(path => Version.TryParse(Path.GetFileName(path), out var version) ? version : null)
            .Where(version => version is { Major: 10, Minor: 0, Build: >= 0, Revision: -1 })
            .Max();
    }

    private static bool IsX64Image(string path)
    {
        if (!File.Exists(path))
            return false;

        using var image = new PEReader(File.OpenRead(path));
        return image.PEHeaders.PEHeader?.Magic == PEMagic.PE32Plus
            && image.PEHeaders.CoffHeader.Machine == Machine.Amd64;
    }
}
