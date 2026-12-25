using System;
using System.IO;
using _1RM.Service;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Service;

[TestClass]
public class ScoopInstallationTests
{
    [TestMethod]
    public void OnlyManagedInstallationsUseAValidCurrentTarget()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var version = root.CreateSubdirectory("2.0.15").FullName;
            var current = root.CreateSubdirectory("current").FullName;
            var exe = Path.Combine(version, "RemoteX.exe");
            var target = Path.Combine(current, "RemoteX.exe");
            Assert.IsFalse(ScoopInstallation.HasMarker(version));
            File.WriteAllText(Path.Combine(version, "SCOOP_MANAGED"), "");
            Assert.IsTrue(ScoopInstallation.HasMarker(version));
            Assert.AreEqual(exe, ScoopInstallation.ResolveTarget(exe, true));
            File.WriteAllText(target, "");
            Assert.AreEqual(exe, ScoopInstallation.ResolveTarget(exe, true));
            File.WriteAllText(Path.Combine(current, "SCOOP_MANAGED"), "");
            Assert.AreEqual(exe, ScoopInstallation.ResolveTarget(exe, false));
            Assert.AreEqual(target, ScoopInstallation.ResolveTarget(exe, true));
            Assert.AreEqual(target, ScoopInstallation.ResolveTarget(target, true));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    public void ManagedProfileCannotSilentlyFallBackToAnUnlinkedVersionDirectory()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            root.CreateSubdirectory("data");
            Assert.ThrowsException<DirectoryNotFoundException>(() => ScoopInstallation.ProfilePaths(root.FullName));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    [DataRow(@"current\logs\RemoteX.log.md")]
    [DataRow(@"2.0.15\RemoteX.db")]
    [DataRow(@"2.0.16\data\..\custom.db")]
    [DataRow(@"CURRENT\subfolder\custom.db")]
    public void RiskySelectionRequiresExplicitConsent(string relative)
    {
        var root = Path.Combine(Path.GetTempPath(), "apps", "remotex");
        var install = Path.Combine(root, "current") + Path.DirectorySeparatorChar;
        var path = Path.Combine(root, relative);
        var profile = Path.Combine(Path.GetTempPath(), "persist", "remotex", "data");
        Assert.IsNull(ScoopInstallation.ResolveSelection(path, install, profile, _ => false));
        Assert.AreEqual(Path.GetFullPath(path), ScoopInstallation.ResolveSelection(path, install, profile, _ => true));
    }

    [TestMethod]
    public void ExternalAndPersistedPathsDoNotPrompt()
    {
        var root = Path.GetTempPath();
        var install = Path.Combine(root, "apps", "remotex", "2.0.15");
        var profile = Path.Combine(root, "persist", "remotex", "data");
        foreach (var path in new[] { Path.Combine(profile, "RemoteX.db"), Path.Combine(root, "Logs", "RemoteX.log.md"),
                     Path.Combine(root, "apps", "remotex-backup", "custom.db") })
        {
            Assert.AreEqual(path, ScoopInstallation.ResolveSelection(path, install, profile, _ => throw new AssertFailedException()));
        }
    }

    [TestMethod]
    public void UnlinkedDataDirectoryStillRequiresConfirmation()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var install = root.CreateSubdirectory("apps/remotex/current");
            var path = Path.Combine(install.CreateSubdirectory("data").FullName, "test.db");
            Assert.IsNull(ScoopInstallation.ResolveSelection(path, install.FullName, root.FullName, _ => false));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    public void RelativeDatabaseUsesProfileAndExplicitPathIsRetained()
    {
        var profile = Path.Combine(Path.GetTempPath(), "RemoteX");
        Assert.AreEqual(Path.Combine(profile, "RemoteX.db"), ScoopInstallation.DatabasePath("./RemoteX.db", profile));
        var custom = Path.Combine(Path.GetTempPath(), "custom.db");
        Assert.AreEqual(custom, ScoopInstallation.DatabasePath(custom, profile));
    }
}
