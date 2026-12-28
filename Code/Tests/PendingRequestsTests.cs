using UDM08.Client.Services;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

[TestClass]
public sealed class PendingRequestsTests
{
    [TestMethod]
    public async Task Register_RejectsDuplicateAndKeepsOriginalTask()
    {
        var pending = new PendingRequests();
        var first = pending.Register("abc");
        Assert.ThrowsExactly<InvalidOperationException>(() => { pending.Register("abc"); });
        var ack = ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, "abc");
        Assert.IsTrue(pending.TryComplete(ack));
        Assert.AreSame(ack, await first);
        Assert.IsFalse(pending.TryComplete(ack));
    }

    [TestMethod]
    public async Task Complete_IgnoresOtherPacketTypesAndUnknownIds()
    {
        var pending = new PendingRequests();
        var task = pending.Register("abc");
        Assert.IsFalse(pending.TryComplete(ChatEnvelope.CreateEmpty(PacketType.MessageReceived, "abc")));
        Assert.IsFalse(pending.TryComplete(ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, "ABC")));
        Assert.IsFalse(task.IsCompleted);
        var error = ChatEnvelope.CreateEmpty(PacketType.Error, "abc");
        Assert.IsTrue(pending.TryComplete(error));
        Assert.AreSame(error, await task);
    }

    [TestMethod]
    public void CancelAll_ClearsOnlyPendingRequests()
    {
        var pending = new PendingRequests();
        var first = pending.Register("one");
        var second = pending.Register("two");
        pending.Cancel("one");
        Assert.IsTrue(first.IsCanceled);
        Assert.IsFalse(second.IsCompleted);
        pending.CancelAll();
        Assert.IsTrue(second.IsCanceled);
        Assert.IsFalse(pending.TryComplete(ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, "two")));
    }
}
