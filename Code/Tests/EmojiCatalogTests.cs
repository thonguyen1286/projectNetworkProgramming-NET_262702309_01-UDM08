using System.Text;
using UDM08.Client.Services;

namespace UDM08.Tests;

/// <summary>Kiểm thử danh mục Emoji Unicode chia nhóm cho Emoji Picker (TV6 - SCRUM-144).</summary>
[TestClass]
public sealed class EmojiCatalogTests
{
    [TestMethod]
    public void Categories_DuNhomKhongTrungVaHopLeUtf8()
    {
        Assert.IsTrue(EmojiCatalog.Categories.Count >= 4);

        foreach (EmojiCategory cat in EmojiCatalog.Categories)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(cat.Name));
            Assert.IsFalse(string.IsNullOrWhiteSpace(cat.Icon));
            Assert.IsTrue(cat.Emojis.Count > 0);
            Assert.AreEqual(cat.Emojis.Count, cat.Emojis.Distinct().Count(), $"Trùng emoji trong nhóm {cat.Name}");

            foreach (string emoji in cat.Emojis)
                Assert.AreEqual(emoji, Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(emoji)));
        }
    }
}
