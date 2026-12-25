using System.IO;
using _1RM.View.Settings.General;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.ViewModel;

[TestClass]
public class LogExplorerTests
{
    [TestMethod]
    public void OpensFolderUntilDatedLogExistsThenSelectsIt()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var directory = Path.Combine(root.FullName, "Program Files", "RemoteX", ".logs");
            var file = Path.Combine(directory, "RemoteX.log_20261225.md");
            var open = GeneralSettingViewModel.LogExplorerStartInfo(file);
            Assert.IsTrue(open.UseShellExecute);
            Assert.AreEqual(directory, open.FileName);
            Assert.IsTrue(Directory.Exists(directory));
            Assert.IsFalse(File.Exists(file));
            File.WriteAllText(file, "test");
            var select = GeneralSettingViewModel.LogExplorerStartInfo(file);
            Assert.AreEqual("explorer.exe", select.FileName);
            Assert.AreEqual($"/select,\"{file}\"", select.Arguments);
        }
        finally
        {
            root.Delete(true);
        }
    }
}
