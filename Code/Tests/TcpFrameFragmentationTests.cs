using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class TcpFrameFragmentationTests
{
    private static async Task<(TcpListener Listener, TcpClient Client, TcpClient ServerPeer)> CreateTcpPairAsync(
        CancellationToken cancellationToken)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var client = new TcpClient { NoDelay = true };
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cancellationToken).AsTask();
        TcpClient serverPeer = await listener.AcceptTcpClientAsync(cancellationToken);
        serverPeer.NoDelay = true;
        await connectTask;

        return (listener, client, serverPeer);
    }

    private static async Task<List<ChatEnvelope>> ReadAllCompleteFramesUntilEofAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        var frames = new List<ChatEnvelope>();
        await ReadFramesCollectingAsync(stream, frames, cancellationToken);
        return frames;
    }

    private static async Task ReadFramesCollectingAsync(
        Stream stream,
        List<ChatEnvelope> destination,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            ChatEnvelope? frame = await FrameReader.ReadFrameAsync(stream, cancellationToken);
            if (frame == null)
            {
                break;
            }

            destination.Add(frame);
        }
    }

    [TestMethod]
    public async Task TcpNetworkStream_WhenSingleFrameIsFragmentedByteByByteAcrossHeaderAndPayload_ShouldReadExactFrame()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        (TcpListener listener, TcpClient client, TcpClient serverPeer) = await CreateTcpPairAsync(cts.Token);

        using (listener)
        using (client)
        using (serverPeer)
        {
            var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
            {
                RecipientId = "u-02",
                Content = "Kiểm tra cắt gói từng mảnh nhỏ trên TCP\nCó emoji 🚀🔥",
                ReplyToMessageId = "msg-10"
            }, "frag-single-1");

            byte[] frameBytes = FrameWriter.BuildFrame(envelope);
            int[] chunkSizes = [1, 1, 1, 1, 2, 3, 5, 8, 13];
            NetworkStream serverStream = serverPeer.GetStream();

            Task sendTask = Task.Run(async () =>
            {
                int offset = 0;
                int chunkIndex = 0;

                while (offset < frameBytes.Length)
                {
                    int size = chunkSizes[chunkIndex % chunkSizes.Length];
                    int count = Math.Min(size, frameBytes.Length - offset);
                    await serverStream.WriteAsync(frameBytes.AsMemory(offset, count), cts.Token);
                    await serverStream.FlushAsync(cts.Token);
                    offset += count;
                    chunkIndex++;
                    await Task.Delay(2, cts.Token);
                }

                serverPeer.Client.Shutdown(SocketShutdown.Send);
            }, cts.Token);

            List<ChatEnvelope> received = await ReadAllCompleteFramesUntilEofAsync(client.GetStream(), cts.Token);
            await sendTask;

            Assert.HasCount(1, received);
            Assert.AreEqual(PacketType.SendMessage, received[0].Type);
            Assert.AreEqual("frag-single-1", received[0].RequestId);

            SendMessageDto? restored = received[0].GetPayload<SendMessageDto>();
            Assert.IsNotNull(restored);
            Assert.AreEqual("u-02", restored.RecipientId);
            Assert.AreEqual("msg-10", restored.ReplyToMessageId);
            Assert.AreEqual("Kiểm tra cắt gói từng mảnh nhỏ trên TCP\nCó emoji 🚀🔥", restored.Content);
        }
    }

    [TestMethod]
    public async Task TcpNetworkStream_WhenMultipleFramesStickTogetherInOneBuffer_ShouldReadAllFramesInOrder()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        (TcpListener listener, TcpClient client, TcpClient serverPeer) = await CreateTcpPairAsync(cts.Token);

        using (listener)
        using (client)
        using (serverPeer)
        {
            ChatEnvelope[] expected = [
                ChatEnvelope.Create(PacketType.Hello, new HelloDto { DisplayName = "Minh Quân", AvatarId = "avatar_01" }, "stick-1"),
                ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto { RecipientId = "u-02", Content = "Tin nhắn 1" }, "stick-2"),
                ChatEnvelope.Create(PacketType.TypingIndicator, new TypingIndicatorDto { SenderId = "u-01", RecipientId = "u-02", IsTyping = true }, "stick-3"),
                ChatEnvelope.Create(PacketType.ForwardMessage, new ForwardMessageDto { OriginalMessageId = "msg-1", RecipientId = "u-03" }, "stick-4"),
                ChatEnvelope.CreateEmpty(PacketType.Ping, "stick-5"),
                ChatEnvelope.CreateEmpty(PacketType.Pong, "stick-6")
            ];

            byte[] coalescedBuffer = expected.SelectMany(FrameWriter.BuildFrame).ToArray();
            NetworkStream serverStream = serverPeer.GetStream();

            await serverStream.WriteAsync(coalescedBuffer, cts.Token);
            await serverStream.FlushAsync(cts.Token);
            serverPeer.Client.Shutdown(SocketShutdown.Send);

            List<ChatEnvelope> received = await ReadAllCompleteFramesUntilEofAsync(client.GetStream(), cts.Token);

            Assert.HasCount(expected.Length, received);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i].Type, received[i].Type);
                Assert.AreEqual(expected[i].RequestId, received[i].RequestId);
            }

            Assert.AreEqual("Minh Quân", received[0].GetPayload<HelloDto>()?.DisplayName);
            Assert.AreEqual("Tin nhắn 1", received[1].GetPayload<SendMessageDto>()?.Content);
            Assert.IsTrue(received[2].GetPayload<TypingIndicatorDto>()?.IsTyping);
            Assert.AreEqual("msg-1", received[3].GetPayload<ForwardMessageDto>()?.OriginalMessageId);
        }
    }

    [TestMethod]
    public async Task TcpNetworkStream_WhenFramesAreBothCoalescedAndSplitAcrossReads_ShouldReassembleAllFrames()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        (TcpListener listener, TcpClient client, TcpClient serverPeer) = await CreateTcpPairAsync(cts.Token);

        using (listener)
        using (client)
        using (serverPeer)
        {
            string longVietnameseText = string.Concat(Enumerable.Repeat("Lập trình mạng TCP C# 😀 ", 120));
            byte[] f1 = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Ping, "combo-1"));
            byte[] f2 = FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
            {
                RecipientId = "u-02",
                Content = longVietnameseText
            }, "combo-2"));
            byte[] f3 = FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.MessageReceived, new MessageDto
            {
                MessageId = "msg-99",
                SenderId = "u-01",
                SenderName = "Quân",
                SenderAvatarId = "avatar_01",
                RecipientId = "u-02",
                Content = "Tin chuyển tiếp",
                IsForwarded = true,
                ForwardedFromSenderName = "Bình"
            }, "combo-3"));
            byte[] f4 = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Goodbye, "combo-4"));

            byte[] allBytes = [.. f1, .. f2, .. f3, .. f4];
            int[] cutPoints = [
                f1.Length + 1,
                f1.Length + 3,
                f1.Length + 100,
                f1.Length + f2.Length + 2,
                f1.Length + f2.Length + 40,
                allBytes.Length - 3,
                allBytes.Length
            ];

            NetworkStream serverStream = serverPeer.GetStream();
            Task sendTask = Task.Run(async () =>
            {
                int previousCut = 0;
                foreach (int cut in cutPoints)
                {
                    await serverStream.WriteAsync(allBytes.AsMemory(previousCut, cut - previousCut), cts.Token);
                    await serverStream.FlushAsync(cts.Token);
                    previousCut = cut;
                    await Task.Delay(3, cts.Token);
                }

                serverPeer.Client.Shutdown(SocketShutdown.Send);
            }, cts.Token);

            List<ChatEnvelope> received = await ReadAllCompleteFramesUntilEofAsync(client.GetStream(), cts.Token);
            await sendTask;

            Assert.HasCount(4, received);
            Assert.AreEqual("combo-1", received[0].RequestId);
            Assert.AreEqual("combo-2", received[1].RequestId);
            Assert.AreEqual(longVietnameseText, received[1].GetPayload<SendMessageDto>()?.Content);
            Assert.AreEqual("combo-3", received[2].RequestId);
            Assert.IsTrue(received[2].GetPayload<MessageDto>()?.IsForwarded);
            Assert.AreEqual("Bình", received[2].GetPayload<MessageDto>()?.ForwardedFromSenderName);
            Assert.AreEqual("combo-4", received[3].RequestId);
        }
    }

    [TestMethod]
    public async Task TcpNetworkStream_WhenEofOccursMidHeaderAfterCompleteFrames_ShouldNotProduceIncompleteFrame()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpListener listener, TcpClient client, TcpClient serverPeer) = await CreateTcpPairAsync(cts.Token);

        using (listener)
        using (client)
        using (serverPeer)
        {
            byte[] valid1 = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Ping, "eof-h-1"));
            byte[] valid2 = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Pong, "eof-h-2"));
            byte[] partialHeader = [0x00, 0x00, 0x01];
            byte[] wireBytes = [.. valid1, .. valid2, .. partialHeader];

            NetworkStream serverStream = serverPeer.GetStream();
            await serverStream.WriteAsync(wireBytes, cts.Token);
            await serverStream.FlushAsync(cts.Token);
            serverPeer.Client.Shutdown(SocketShutdown.Send);

            NetworkStream clientStream = client.GetStream();
            var received = new List<ChatEnvelope>();

            await Assert.ThrowsExactlyAsync<EndOfStreamException>(
                () => ReadFramesCollectingAsync(clientStream, received, cts.Token));

            Assert.HasCount(2, received);
            Assert.AreEqual("eof-h-1", received[0].RequestId);
            Assert.AreEqual("eof-h-2", received[1].RequestId);
        }
    }

    [TestMethod]
    public async Task TcpNetworkStream_WhenEofOccursMidPayload_ShouldNotProduceIncompleteFrame()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpListener listener, TcpClient client, TcpClient serverPeer) = await CreateTcpPairAsync(cts.Token);

        using (listener)
        using (client)
        using (serverPeer)
        {
            byte[] valid1 = FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
            {
                RecipientId = "u-02",
                Content = "Tin hợp lệ trước khi mất kết nối"
            }, "eof-p-1"));

            byte[] headerForTruncated = new byte[ProtocolConstants.LengthPrefixSize];
            BinaryPrimitives.WriteInt32BigEndian(headerForTruncated, 120);
            byte[] partialPayload = "{\"type\":20,\"requestId\":\"cut"u8.ToArray();
            byte[] wireBytes = [.. valid1, .. headerForTruncated, .. partialPayload];

            NetworkStream serverStream = serverPeer.GetStream();
            await serverStream.WriteAsync(wireBytes, cts.Token);
            await serverStream.FlushAsync(cts.Token);
            serverPeer.Client.Shutdown(SocketShutdown.Send);

            NetworkStream clientStream = client.GetStream();
            var received = new List<ChatEnvelope>();

            await Assert.ThrowsExactlyAsync<EndOfStreamException>(
                () => ReadFramesCollectingAsync(clientStream, received, cts.Token));

            Assert.HasCount(1, received);
            Assert.AreEqual("eof-p-1", received[0].RequestId);
            Assert.AreEqual("Tin hợp lệ trước khi mất kết nối", received[0].GetPayload<SendMessageDto>()?.Content);
        }
    }

    [TestMethod]
    public async Task TcpNetworkStream_WhenConnectionClosesAfterOneByteOfFirstHeader_ShouldProduceZeroFrames()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpListener listener, TcpClient client, TcpClient serverPeer) = await CreateTcpPairAsync(cts.Token);

        using (listener)
        using (client)
        using (serverPeer)
        {
            NetworkStream serverStream = serverPeer.GetStream();
            await serverStream.WriteAsync(new byte[] { 0x00 }, cts.Token);
            await serverStream.FlushAsync(cts.Token);
            serverPeer.Client.Shutdown(SocketShutdown.Send);

            NetworkStream clientStream = client.GetStream();
            var received = new List<ChatEnvelope>();

            await Assert.ThrowsExactlyAsync<EndOfStreamException>(
                () => ReadFramesCollectingAsync(clientStream, received, cts.Token));

            Assert.IsEmpty(received);
        }
    }
}
