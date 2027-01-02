using System.Text;
using UDM08.Client.Services;
using UDM08.Client.Views;

namespace UDM08.Tests;

/// <summary>Kiểm thử danh mục Emoji Unicode và chèn Emoji tại con trỏ (TV6 - SCRUM-144, SCRUM-145).</summary>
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

    [TestMethod]
    public void InsertEmojiAtCaret_ChenDungViTriVaThayTheDoanBoiDen()
    {
        // Chèn vào giữa chuỗi đang soạn.
        var (midText, midCaret) = ChatAreaView.InsertEmojiAtCaret("Xin chào bạn", 8, 0, "😀");
        Assert.AreEqual("Xin chào😀 bạn", midText);
        Assert.AreEqual(8 + "😀".Length, midCaret);

        // Chèn đè lên đoạn văn bản đang bôi đen.
        var (repText, repCaret) = ChatAreaView.InsertEmojiAtCaret("Chào [ten] nhé", 5, 5, "👍");
        Assert.AreEqual("Chào 👍 nhé", repText);
        Assert.AreEqual(5 + "👍".Length, repCaret);
    }
}
