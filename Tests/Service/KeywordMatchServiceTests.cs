using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using _1RM.Service;

namespace Tests.Service;

[TestClass]
public class KeywordMatchServiceTests
{
    [TestMethod]
    public void AppExposesTheSameBuiltInProviderNames()
    {
        var providers = KeywordMatchService.GetMatchProviderInfos();
        CollectionAssert.AreEquivalent(new[]
        {
            "DirectMatchProvider", "InitialsMatchProvider", "DiscreteMatchProvider",
            "ChineseZhCnPinYinMatchProvider", "ChineseZhCnPinYinInitialsMatchProvider"
        }, providers.Select(p => p.Name).ToArray());
    }

    [DataTestMethod]
    [DataRow("DirectMatchProvider", "Server", "erv", "011100")]
    [DataRow("InitialsMatchProvider", "Hello World", "hw", "10000010000")]
    [DataRow("DiscreteMatchProvider", "Server", "sv", "100100")]
    [DataRow("ChineseZhCnPinYinMatchProvider", "你好世界", "nihao", "1100")]
    [DataRow("ChineseZhCnPinYinInitialsMatchProvider", "你好世界", "nh", "1100")]
    public void ConfiguredProviderMatchesAndHighlightsOriginalText(
        string provider, string name, string query, string highlights)
    {
        var service = new KeywordMatchService();
        service.Init([provider]);
        service.UpdateMatchCache(name);

        var result = service.Match([name], [query]);

        Assert.IsTrue(result.IsMatchAllKeywords);
        CollectionAssert.AreEqual(highlights.Select(c => c == '1').ToArray(), result.HitFlags.Single());
    }
}
