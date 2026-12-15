using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

[TestClass]
public class ChatEnvelopeTests
{
    [TestMethod]
    public void Create_And_FromJson_ShouldPreserveEnvelopeAndPayload()
    {
        var hello = new HelloDto
        {
            DisplayName = "Minh Quân",
            AvatarId = "avatar_01"
        };

        var envelope = ChatEnvelope.Create(PacketType.Hello, hello, "req-001");
        string json = envelope.ToJson();
        ChatEnvelope? restored = ChatEnvelope.FromJson(json);

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.Hello, restored.Type);
        Assert.AreEqual("req-001", restored.RequestId);

        HelloDto? restoredPayload = restored.GetPayload<HelloDto>();
        Assert.IsNotNull(restoredPayload);
        Assert.AreEqual("Minh Quân", restoredPayload.DisplayName);
        Assert.AreEqual("avatar_01", restoredPayload.AvatarId);
    }

    [TestMethod]
    public void ToUtf8Bytes_And_FromUtf8Bytes_ShouldRoundTripCorrectly()
    {
        var ping = new PingDto
        {
            SentAtUtc = new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero)
        };

        var envelope = ChatEnvelope.Create(PacketType.Ping, ping, "req-ping-1");
        byte[] bytes = envelope.ToUtf8Bytes();
        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(bytes);

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.Ping, restored.Type);
        Assert.AreEqual("req-ping-1", restored.RequestId);

        PingDto? restoredPing = restored.GetPayload<PingDto>();
        Assert.IsNotNull(restoredPing);
        Assert.AreEqual(ping.SentAtUtc, restoredPing.SentAtUtc);
    }

    [TestMethod]
    public void CreateEmpty_ShouldHaveNullPayload()
    {
        var envelope = ChatEnvelope.CreateEmpty(PacketType.Goodbye, "req-bye");
        string json = envelope.ToJson();
        ChatEnvelope? restored = ChatEnvelope.FromJson(json);

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.Goodbye, restored.Type);
        Assert.AreEqual("req-bye", restored.RequestId);
        Assert.IsNull(restored.GetPayload<GoodbyeDto>());
    }

    [TestMethod]
    public void FromJson_And_FromUtf8Bytes_WithEmptyInput_ShouldReturnNull()
    {
        Assert.IsNull(ChatEnvelope.FromJson(""));
        Assert.IsNull(ChatEnvelope.FromJson("   "));
        Assert.IsNull(ChatEnvelope.FromUtf8Bytes(Array.Empty<byte>()));
    }

    [TestMethod]
    public void FromJson_WithInvalidJson_ShouldThrowJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() => ChatEnvelope.FromJson("{ invalid json"));
    }
}
