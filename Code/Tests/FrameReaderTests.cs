using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class FrameReaderTests
{
    [TestMethod]
    public async Task ReadFrameAsync_ShouldReadCompleteFrameWrittenByFrameWriter()
    {
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = "Hello from FrameReader"
        };
        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto, "req-read-1");
        byte[] frame = FrameWriter.BuildFrame(envelope);

        using var stream = new MemoryStream(frame);
        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.SendMessage, restored.Type);
        Assert.AreEqual("req-read-1", restored.RequestId);

        SendMessageDto? restoredDto = restored.GetPayload<SendMessageDto>();
        Assert.IsNotNull(restoredDto);
        Assert.AreEqual("u-02", restoredDto.RecipientId);
        Assert.AreEqual("Hello from FrameReader", restoredDto.Content);
    }

    [TestMethod]
    public async Task ReadExactBytesAsync_WhenStreamReturnsSmallChunks_ShouldReadAllBytes()
    {
        byte[] expected = Encoding.UTF8.GetBytes("Du lieu chia nho thanh tung manh");
        using var stream = new ChunkedReadStream(expected, 2);

        byte[] actual = await FrameReader.ReadExactBytesAsync(stream, expected.Length);

        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenHeaderAndPayloadAreSplit_ShouldReassembleFrame()
    {
        var dto = new HelloDto
        {
            DisplayName = "Minh Quân",
            AvatarId = "avatar_01"
        };
        var envelope = ChatEnvelope.Create(PacketType.Hello, dto, "req-split-1");
        byte[] frame = FrameWriter.BuildFrame(envelope);

        using var stream = new ChunkedReadStream(frame, 1);
        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.Hello, restored.Type);
        Assert.AreEqual("req-split-1", restored.RequestId);

        HelloDto? restoredHello = restored.GetPayload<HelloDto>();
        Assert.IsNotNull(restoredHello);
        Assert.AreEqual("Minh Quân", restoredHello.DisplayName);
        Assert.AreEqual("avatar_01", restoredHello.AvatarId);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenMultipleFramesAreBackToBack_ShouldReadInOrder()
    {
        var first = ChatEnvelope.CreateEmpty(PacketType.Ping, "req-1");
        var second = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-03",
            Content = "Tin nhắn thứ hai\nXuống dòng có emoji 😀🎉"
        }, "req-2");
        var third = ChatEnvelope.CreateEmpty(PacketType.Goodbye, "req-3");

        byte[] combined = [
            .. FrameWriter.BuildFrame(first),
            .. FrameWriter.BuildFrame(second),
            .. FrameWriter.BuildFrame(third)
        ];

        using var stream = new ChunkedReadStream(combined, 3);

        ChatEnvelope? read1 = await FrameReader.ReadFrameAsync(stream);
        ChatEnvelope? read2 = await FrameReader.ReadFrameAsync(stream);
        ChatEnvelope? read3 = await FrameReader.ReadFrameAsync(stream);
        ChatEnvelope? readEof = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(read1);
        Assert.AreEqual(PacketType.Ping, read1.Type);
        Assert.AreEqual("req-1", read1.RequestId);

        Assert.IsNotNull(read2);
        Assert.AreEqual(PacketType.SendMessage, read2.Type);
        Assert.AreEqual("req-2", read2.RequestId);
        Assert.AreEqual("Tin nhắn thứ hai\nXuống dòng có emoji 😀🎉", read2.GetPayload<SendMessageDto>()?.Content);

        Assert.IsNotNull(read3);
        Assert.AreEqual(PacketType.Goodbye, read3.Type);
        Assert.AreEqual("req-3", read3.RequestId);

        Assert.IsNull(readEof);
    }

    [TestMethod]
    public async Task ReadFrameAsync_OverTcpNetworkStream_ShouldReadSplitAndConsecutiveFrames()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new TcpClient();
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cts.Token).AsTask();
        using TcpClient serverPeer = await listener.AcceptTcpClientAsync(cts.Token);
        await connectTask;

        var first = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = "Xin chào qua NetworkStream 🚀"
        }, "net-1");
        var second = ChatEnvelope.CreateEmpty(PacketType.Pong, "net-2");

        byte[] firstBytes = FrameWriter.BuildFrame(first);
        byte[] secondBytes = FrameWriter.BuildFrame(second);

        NetworkStream serverStream = serverPeer.GetStream();
        await serverStream.WriteAsync(firstBytes.AsMemory(0, 2), cts.Token);
        await serverStream.WriteAsync(firstBytes.AsMemory(2, 5), cts.Token);
        await serverStream.WriteAsync(firstBytes.AsMemory(7), cts.Token);
        await serverStream.WriteAsync(secondBytes, cts.Token);
        await serverStream.FlushAsync(cts.Token);
        serverPeer.Client.Shutdown(SocketShutdown.Send);

        NetworkStream clientStream = client.GetStream();
        ChatEnvelope? readFirst = await FrameReader.ReadFrameAsync(clientStream, cts.Token);
        ChatEnvelope? readSecond = await FrameReader.ReadFrameAsync(clientStream, cts.Token);
        ChatEnvelope? readEnd = await FrameReader.ReadFrameAsync(clientStream, cts.Token);

        Assert.IsNotNull(readFirst);
        Assert.AreEqual("net-1", readFirst.RequestId);
        Assert.AreEqual("Xin chào qua NetworkStream 🚀", readFirst.GetPayload<SendMessageDto>()?.Content);

        Assert.IsNotNull(readSecond);
        Assert.AreEqual(PacketType.Pong, readSecond.Type);
        Assert.AreEqual("net-2", readSecond.RequestId);

        Assert.IsNull(readEnd);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenStreamIsEmpty_ShouldReturnNull()
    {
        using var stream = new MemoryStream();
        ChatEnvelope? result = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenStreamEndsMidHeader_ShouldThrowEndOfStreamException()
    {
        byte[] partialHeader = [0x00, 0x00];
        using var stream = new MemoryStream(partialHeader);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameReader.ReadFrameAsync(stream));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenStreamEndsMidPayload_ShouldThrowEndOfStreamException()
    {
        byte[] truncatedFrame = new byte[ProtocolConstants.LengthPrefixSize + 4];
        BinaryPrimitives.WriteInt32BigEndian(truncatedFrame.AsSpan(0, ProtocolConstants.LengthPrefixSize), 20);
        truncatedFrame[4] = (byte)'{';

        using var stream = new MemoryStream(truncatedFrame);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameReader.ReadFrameAsync(stream));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public async Task ReadFrameAsync_WhenHeaderLengthIsZeroOrNegative_ShouldThrowInvalidFrame(int invalidLength)
    {
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(header, invalidLength);

        using var stream = new MemoryStream(header);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(() => FrameReader.ReadFrameAsync(stream));
        Assert.AreEqual(ErrorCode.InvalidFrame, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenHeaderLengthExceeds64KiB_ShouldThrowPayloadTooLarge()
    {
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(header, ProtocolConstants.MaxPayloadSizeBytes + 1);

        using var stream = new MemoryStream(header);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(() => FrameReader.ReadFrameAsync(stream));
        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenPayloadIsInvalidJson_ShouldThrowInvalidJson()
    {
        byte[] badJson = Encoding.UTF8.GetBytes("{ invalid json");
        byte[] frame = new byte[ProtocolConstants.LengthPrefixSize + badJson.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize), badJson.Length);
        Buffer.BlockCopy(badJson, 0, frame, ProtocolConstants.LengthPrefixSize, badJson.Length);

        using var stream = new MemoryStream(frame);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(() => FrameReader.ReadFrameAsync(stream));
        Assert.AreEqual(ErrorCode.InvalidJson, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenPacketTypeIsUndefined_ShouldThrowUnsupportedMessageType()
    {
        byte[] jsonBytes = Encoding.UTF8.GetBytes("{\"type\":9999,\"requestId\":\"req-bad-type\"}");
        byte[] frame = new byte[ProtocolConstants.LengthPrefixSize + jsonBytes.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize), jsonBytes.Length);
        Buffer.BlockCopy(jsonBytes, 0, frame, ProtocolConstants.LengthPrefixSize, jsonBytes.Length);

        using var stream = new MemoryStream(frame);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(() => FrameReader.ReadFrameAsync(stream));
        Assert.AreEqual(ErrorCode.UnsupportedMessageType, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        byte[] frame = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Ping));
        using var stream = new MemoryStream(frame);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => FrameReader.ReadFrameAsync(stream, cts.Token));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenFramesAreCoalescedAndSplitAcrossBoundaries_ShouldReadAllFrames()
    {
        var frame1 = FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = "Gói 1 đầy đủ"
        }, "mix-1"));
        var frame2 = FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-03",
            Content = "Gói 2 bị cắt ngang header và payload\nCó tiếng Việt 🎉"
        }, "mix-2"));
        var frame3 = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Pong, "mix-3"));

        byte[] combined = [.. frame1, .. frame2, .. frame3];
        int split1 = frame1.Length + 2;
        int split2 = frame1.Length + ProtocolConstants.LengthPrefixSize + 7;

        using var stream = new SegmentedReadStream([
            combined[..split1],
            combined[split1..split2],
            combined[split2..]
        ]);

        ChatEnvelope? read1 = await FrameReader.ReadFrameAsync(stream);
        ChatEnvelope? read2 = await FrameReader.ReadFrameAsync(stream);
        ChatEnvelope? read3 = await FrameReader.ReadFrameAsync(stream);
        ChatEnvelope? readEnd = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(read1);
        Assert.AreEqual("mix-1", read1.RequestId);
        Assert.AreEqual("Gói 1 đầy đủ", read1.GetPayload<SendMessageDto>()?.Content);

        Assert.IsNotNull(read2);
        Assert.AreEqual("mix-2", read2.RequestId);
        Assert.AreEqual("Gói 2 bị cắt ngang header và payload\nCó tiếng Việt 🎉", read2.GetPayload<SendMessageDto>()?.Content);

        Assert.IsNotNull(read3);
        Assert.AreEqual(PacketType.Pong, read3.Type);
        Assert.AreEqual("mix-3", read3.RequestId);

        Assert.IsNull(readEnd);
    }

    [TestMethod]
    public async Task ReadFrameAsync_OverTcpNetworkStream_WhenFramesArriveCoalescedInSingleSend_ShouldSeparateCorrectly()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new TcpClient();
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cts.Token).AsTask();
        using TcpClient serverPeer = await listener.AcceptTcpClientAsync(cts.Token);
        await connectTask;

        var f1 = ChatEnvelope.Create(PacketType.Hello, new HelloDto { DisplayName = "An", AvatarId = "avatar_01" }, "sticky-1");
        var f2 = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto { RecipientId = "u-02", Content = "Chào Bình 👋" }, "sticky-2");
        var f3 = ChatEnvelope.CreateEmpty(PacketType.Ping, "sticky-3");

        byte[] coalesced = [
            .. FrameWriter.BuildFrame(f1),
            .. FrameWriter.BuildFrame(f2),
            .. FrameWriter.BuildFrame(f3)
        ];

        NetworkStream serverStream = serverPeer.GetStream();
        await serverStream.WriteAsync(coalesced, cts.Token);
        await serverStream.FlushAsync(cts.Token);
        serverPeer.Client.Shutdown(SocketShutdown.Send);

        NetworkStream clientStream = client.GetStream();
        ChatEnvelope? r1 = await FrameReader.ReadFrameAsync(clientStream, cts.Token);
        ChatEnvelope? r2 = await FrameReader.ReadFrameAsync(clientStream, cts.Token);
        ChatEnvelope? r3 = await FrameReader.ReadFrameAsync(clientStream, cts.Token);
        ChatEnvelope? rEnd = await FrameReader.ReadFrameAsync(clientStream, cts.Token);

        Assert.IsNotNull(r1);
        Assert.AreEqual("sticky-1", r1.RequestId);
        Assert.AreEqual("An", r1.GetPayload<HelloDto>()?.DisplayName);

        Assert.IsNotNull(r2);
        Assert.AreEqual("sticky-2", r2.RequestId);
        Assert.AreEqual("Chào Bình 👋", r2.GetPayload<SendMessageDto>()?.Content);

        Assert.IsNotNull(r3);
        Assert.AreEqual(PacketType.Ping, r3.Type);
        Assert.AreEqual("sticky-3", r3.RequestId);

        Assert.IsNull(rEnd);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenStreamEndsImmediatelyAfterHeader_ShouldThrowEndOfStreamException()
    {
        byte[] headerOnly = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(headerOnly, 16);

        using var stream = new MemoryStream(headerOnly);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameReader.ReadFrameAsync(stream));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenSecondFrameEndsMidHeader_ShouldReadFirstAndThrowOnSecond()
    {
        byte[] firstFrame = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Ping, "ok-1"));
        byte[] partialSecondHeader = [0x00, 0x00, 0x00];
        byte[] data = [.. firstFrame, .. partialSecondHeader];

        using var stream = new ChunkedReadStream(data, 2);

        ChatEnvelope? first = await FrameReader.ReadFrameAsync(stream);
        Assert.IsNotNull(first);
        Assert.AreEqual("ok-1", first.RequestId);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameReader.ReadFrameAsync(stream));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenSecondFrameEndsMidPayload_ShouldReadFirstAndThrowOnSecond()
    {
        byte[] firstFrame = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Ping, "ok-1"));
        byte[] secondFrame = FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = "Gói thứ hai bị cắt giữa chừng"
        }, "cut-2"));
        byte[] truncatedSecond = secondFrame[..(secondFrame.Length - 5)];
        byte[] data = [.. firstFrame, .. truncatedSecond];

        using var stream = new ChunkedReadStream(data, 5);

        ChatEnvelope? first = await FrameReader.ReadFrameAsync(stream);
        Assert.IsNotNull(first);
        Assert.AreEqual("ok-1", first.RequestId);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameReader.ReadFrameAsync(stream));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenCancelledMidFrame_ShouldThrowOperationCanceledException()
    {
        byte[] frame = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Ping, "cancel-mid"));
        using var cts = new CancellationTokenSource();
        using var stream = new CancelAfterFirstReadStream(frame[..10], cts);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => FrameReader.ReadFrameAsync(stream, cts.Token));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenStreamIsNotReadable_ShouldThrowArgumentException()
    {
        using var stream = new NonReadableStream();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => FrameReader.ReadFrameAsync(stream));
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenPayloadIsExactly64KiB_ShouldReadSuccessfully()
    {
        var template = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = string.Empty
        }, "max-64k");
        int baseLength = template.ToUtf8Bytes().Length;
        int paddingLength = ProtocolConstants.MaxPayloadSizeBytes - baseLength;

        var exactEnvelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = new string('a', paddingLength)
        }, "max-64k");
        exactEnvelope.TimestampUtc = template.TimestampUtc;

        byte[] frame = FrameWriter.BuildFrame(exactEnvelope);
        Assert.HasCount(ProtocolConstants.LengthPrefixSize + ProtocolConstants.MaxPayloadSizeBytes, frame);

        using var stream = new ChunkedReadStream(frame, 4096);
        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(restored);
        Assert.AreEqual("max-64k", restored.RequestId);
        Assert.AreEqual(paddingLength, restored.GetPayload<SendMessageDto>()?.Content.Length);
    }

    private sealed class SegmentedReadStream(byte[][] segments) : Stream
    {
        private int _segmentIndex;
        private int _segmentOffset;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            while (_segmentIndex < segments.Length && _segmentOffset >= segments[_segmentIndex].Length)
            {
                _segmentIndex++;
                _segmentOffset = 0;
            }

            if (_segmentIndex >= segments.Length || buffer.IsEmpty)
            {
                return ValueTask.FromResult(0);
            }

            byte[] current = segments[_segmentIndex];
            int count = Math.Min(buffer.Length, current.Length - _segmentOffset);
            current.AsSpan(_segmentOffset, count).CopyTo(buffer.Span);
            _segmentOffset += count;
            return ValueTask.FromResult(count);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class CancelAfterFirstReadStream(byte[] firstChunk, CancellationTokenSource cts) : Stream
    {
        private bool _firstReadDone;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_firstReadDone)
            {
                _firstReadDone = true;
                int count = Math.Min(buffer.Length, firstChunk.Length);
                firstChunk.AsSpan(0, count).CopyTo(buffer.Span);
                cts.Cancel();
                return ValueTask.FromResult(count);
            }

            return ValueTask.FromResult(0);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class NonReadableStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class ChunkedReadStream(byte[] data, int maxChunkSize) : Stream
    {
        private int _offset;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => data.Length;
        public override long Position
        {
            get => _offset;
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_offset >= data.Length || buffer.IsEmpty)
            {
                return ValueTask.FromResult(0);
            }

            int count = Math.Min(maxChunkSize, Math.Min(buffer.Length, data.Length - _offset));
            data.AsSpan(_offset, count).CopyTo(buffer.Span);
            _offset += count;
            return ValueTask.FromResult(count);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_offset >= data.Length || count == 0)
            {
                return 0;
            }

            int toCopy = Math.Min(maxChunkSize, Math.Min(count, data.Length - _offset));
            Buffer.BlockCopy(data, _offset, buffer, offset, toCopy);
            _offset += toCopy;
            return toCopy;
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
