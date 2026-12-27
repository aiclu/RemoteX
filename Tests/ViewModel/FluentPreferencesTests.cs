using _1RM.Service;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.ViewModel
{
    [TestClass]
    [TestCategory("FluentPreview")]
    public class FluentPreferencesTests
    {
        [DataTestMethod]
        [DataRow("Light", false, false)]
        [DataRow("Light", true, false)]
        [DataRow("Dark", true, true)]
        [DataRow("Dark", false, true)]
        [DataRow("System", true, false)]
        [DataRow("System", false, true)]
        [DataRow(null, false, true)]
        [DataRow("unknown", true, false)]
        public void ThemeResolution(string? mode, bool systemLight, bool expected)
        {
            Assert.AreEqual(expected, FluentPreferences.UseDark(mode, systemLight));
        }

        [DataTestMethod]
        [DataRow(null, "List")]
        [DataRow("invalid", "List")]
        [DataRow("List", "List")]
        [DataRow("Card", "Card")]
        [DataRow("Tree", "Tree")]
        public void ViewNormalization(string? value, string expected)
        {
            Assert.AreEqual(expected, FluentPreferences.NormalizeView(value));
        }

        [DataTestMethod]
        [DataRow(null, "Tree", "System", "Tree")]
        [DataRow(false, "Card", "System", "Card")]
        [DataRow(false, "List", "System", "List")]
        [DataRow(true, "Card", "Dark", "Tree")]
        public void UpgradeRetainsActiveViewAndPersistsUnifiedPreferences(bool? enabled, string view, string expectedMode, string expectedView)
        {
            var path = System.IO.Path.GetTempFileName();
            try
            {
                var theme = new Newtonsoft.Json.Linq.JObject { ["FontSize"] = 16 };
                if (enabled.HasValue)
                    theme["Fluent"] = new Newtonsoft.Json.Linq.JObject { ["Enabled"] = enabled.Value, ["Theme"] = "Dark", ["View"] = "Tree" };
                var profile = new Newtonsoft.Json.Linq.JObject {
                    ["General"] = new Newtonsoft.Json.Linq.JObject { ["ServerViewStatus"] = view },
                    ["Theme"] = theme
                };
                System.IO.File.WriteAllText(path, profile.ToString());
                var upgraded = _1RM.Service.Configuration.Load(path)!;
                Assert.AreEqual(expectedMode, upgraded.Theme.ColorMode);
                Assert.AreEqual(expectedView, upgraded.General.ServerViewStatus.ToString());
                Assert.AreEqual(16, upgraded.Theme.FontSize);
                upgraded.Theme.ColorMode = "Light";
                System.IO.File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(upgraded));
                var saved = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(path));
                Assert.IsNull(saved["Theme"]!["Fluent"]);
                var reopened = _1RM.Service.Configuration.Load(path)!;
                Assert.AreEqual("Light", reopened.Theme.ColorMode);
                Assert.AreEqual(expectedView, reopened.General.ServerViewStatus.ToString());
            }
            finally { System.IO.File.Delete(path); }
        }
    }
}
