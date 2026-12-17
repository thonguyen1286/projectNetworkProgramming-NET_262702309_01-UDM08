using Server.Chat;
using UDM08.Shared.DTOs;

namespace UDM08.Tests;

[TestClass]
public sealed class InMemoryMessageStoreTests {

    [TestMethod]
    public void BuildConversationKey_ShouldBeSameForBothDirections() {
        string keyAB = InMemoryMessageStore.BuildConversationKey("u1", "u2");
        string keyBA = InMemoryMessageStore.BuildConversationKey("u2", "u1");

        Assert.AreEqual("u1:u2", keyAB);
        Assert.AreEqual(keyAB, keyBA);
    }

    [TestMethod]
    public void Save_AndGetById_ShouldReturnSavedMessage() {
        var store = new InMemoryMessageStore();
        var msg = new MessageDto {
            MessageId = "m1",
            SenderId = "u1",
            RecipientId = "u2",
            Content = "Xin chào!"
        };

        store.Save(msg);

        MessageDto? found = store.GetById("m1");
        Assert.IsNotNull(found);
        Assert.AreEqual("Xin chào!", found.Content);
        Assert.IsNull(store.GetById("khong-ton-tai"));
    }

    [TestMethod]
    public void Save_TwoDirections_ShouldStoreInSameConversation() {
        var store = new InMemoryMessageStore();

        store.Save(new MessageDto {
            MessageId = "m1",
            SenderId = "u1",
            RecipientId = "u2",
            Content = "Chào B"
        });

        store.Save(new MessageDto {
            MessageId = "m2",
            SenderId = "u2",
            RecipientId = "u1",
            Content = "Chào lại A"
        });

        List<MessageDto> messages = store.GetConversationMessage("u2", "u1");
        Assert.AreEqual(2, messages.Count);
        Assert.AreEqual("m1", messages[0].MessageId);
        Assert.AreEqual("m2", messages[1].MessageId);
    }

    [TestMethod]
    public void GetConversationMessage_ShouldReturnCopyNotOriginalList() {
        var store = new InMemoryMessageStore();
        store.Save(new MessageDto {
            MessageId = "m1",
            SenderId = "u1",
            RecipientId = "u2",
            Content = "Tin gốc"
        });

        List<MessageDto> copy = store.GetConversationMessage("u1", "u2");
        copy.Clear();

        List<MessageDto> afterClear = store.GetConversationMessage("u1", "u2");
        Assert.AreEqual(1, afterClear.Count);
    }
}
