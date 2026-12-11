using System.IO;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using _1RM.Service;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace Tests.Service;

[TestClass]
public class SelfUpdatePackageTests
{
    private const string FrameworkAsset = "RemoteX-2.0.9-net10-x64.zip";
    private const string SelfContainedAsset = "RemoteX-2.0.9-net10-x64-self-contained.zip";
    private const string LegacySelfContainedAsset = "RemoteX-2.0.9-net9-x64-self-contained.zip";
    private const string AssetBaseUrl = "https://example.invalid/download/";

    [DataTestMethod]
    [DataRow(true, FrameworkAsset, "framework-digest")]
    [DataRow(false, SelfContainedAsset, "self-contained-digest")]
    public void SelectsPackageAndDigestForRuntimeAvailability(bool hasDesktopRuntime, string expectedAsset, string expectedDigest)
    {
        var release = CreateRelease(
            Asset(LegacySelfContainedAsset, "legacy-digest"),
            Asset(SelfContainedAsset, "self-contained-digest"),
            Asset(FrameworkAsset, "framework-digest"));

        var package = SelfUpdateService.SelectPackage(release, hasDesktopRuntime);

        Assert.IsNotNull(package);
        Assert.AreEqual("2.0.9", package.Version);
        Assert.AreEqual(AssetBaseUrl + expectedAsset, package.AssetUrl);
        Assert.AreEqual(expectedDigest, package.Sha256);
    }

    [TestMethod]
    public void UsesSelfContainedWhenReleaseHasNoUsableFrameworkDependentPackage()
    {
        var missingUrl = Asset(FrameworkAsset, "framework-digest");
        missingUrl["browser_download_url"] = "";
        var release = CreateRelease(
            Asset("RemoteX-2.0.8-net10-x64.zip", "other-version-digest"),
            missingUrl,
            Asset(SelfContainedAsset, "self-contained-digest"));

        var package = SelfUpdateService.SelectPackage(release, preferFrameworkDependent: true);

        Assert.IsNotNull(package);
        Assert.AreEqual(AssetBaseUrl + SelfContainedAsset, package.AssetUrl);
    }

    [TestMethod]
    public void RequiresSelfContainedWhenDesktopRuntimeIsUnavailable()
    {
        var release = CreateRelease(Asset(FrameworkAsset, "framework-digest"));

        Assert.IsNull(SelfUpdateService.SelectPackage(release, preferFrameworkDependent: false));
    }

    [TestMethod]
    public void FindsSelfContainedPackageOnReleaseWithTheOldAssetName()
    {
        var release = CreateRelease(Asset(LegacySelfContainedAsset, "legacy-digest"));

        var package = SelfUpdateService.SelectPackage(release, preferFrameworkDependent: true);

        Assert.IsNotNull(package);
        Assert.AreEqual(AssetBaseUrl + LegacySelfContainedAsset, package.AssetUrl);
    }

    private static JObject CreateRelease(params JObject[] assets) => new()
    {
        ["tag_name"] = "v2.0.9",
        ["assets"] = new JArray(assets),
    };

    private static JObject Asset(string name, string digest) => new()
    {
        ["name"] = name,
        ["browser_download_url"] = AssetBaseUrl + name,
        ["digest"] = "sha256:" + digest,
    };
}

[TestClass]
public class Net10DesktopRuntimeTests
{
    [DataTestMethod]
    [DataRow("10.0.7", "10.0.9", Machine.Amd64, true)]
    [DataRow(null, "10.0.9", Machine.Amd64, false)]
    [DataRow("10.0.7", "10.0.9", Machine.I386, false)]
    [DataRow("9.0.9", "9.0.9", Machine.Amd64, false)]
    [DataRow("11.0.1", "11.0.1", Machine.Amd64, false)]
    [DataRow("10.0.1-preview.1", "10.0.9", Machine.Amd64, false)]
    [DataRow("10.0.9", "10.0.7", Machine.Amd64, false)]
    public void DetectsCompatibleWindowsDesktopRuntime(string? desktopVersion, string coreVersion, Machine architecture, bool expected)
    {
        var root = TestInit.CreateDirectory();
        try
        {
            WriteImage(Path.Combine(root, "host", "fxr", coreVersion, "hostfxr.dll"), architecture);
            WriteFramework(root, "Microsoft.NETCore.App", coreVersion, "coreclr.dll", architecture);
            if (desktopVersion != null)
                WriteFramework(root, "Microsoft.WindowsDesktop.App", desktopVersion, "wpfgfx_cor3.dll", architecture);

            Assert.AreEqual(expected, Net10DesktopRuntime.IsX64Available(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void WriteFramework(string root, string framework, string version, string imageName, Machine architecture)
    {
        var directory = Path.Combine(root, "shared", framework, version);
        WriteImage(Path.Combine(directory, imageName), architecture);
        File.WriteAllText(Path.Combine(directory, framework + ".deps.json"), "{}");
    }

    private static void WriteImage(string path, Machine architecture)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var image = new ManagedPEBuilder(new PEHeaderBuilder(machine: architecture),
            new MetadataRootBuilder(new MetadataBuilder()), new BlobBuilder());
        var contents = new BlobBuilder();
        image.Serialize(contents);
        using var file = File.Create(path);
        contents.WriteContentTo(file);
    }
}
