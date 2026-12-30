using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Server.Networking;

namespace UDM08.Tests;

[TestClass]
public class ClientSessionSendSyncTests
{
    private sealed class SlowRecordingStream : Stream
    {
        private readonly MemoryStream _buffer = new();
        private readonly int _delayMs;

        public SlowRecordingStream(int delayMs = 2) => _delayMs = delayMs;

        public byte[] ToArray() => _buffer.ToArray();

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _buffer.Length;
        public override long Position { get => _buffer.Position; set => throw new NotSupportedException(); }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            // Ghi từng nửa frame kèm delay nhỏ để lộ lỗi trộn byte nếu thiếu SemaphoreSlim
            int mid = buffer.Length / 2;
            await _buffer.WriteAsync(buffer[..mid], cancellationToken);
            await Task.Delay(_delayMs, cancellationToken);
            await _buffer.WriteAsync(buffer[mid..], cancellationToken);
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => _buffer.Write(buffer, offset, count);
    }

    private sealed class FailingWriteStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => 0;
        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromException(new IOException("Client mat ket noi"));

        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("Client mat ket noi");
    }

    [TestMethod]
    public async Task SendFrameAsync_ConcurrentCalls_DoesNotInterleaveFrames()
    {
        using SlowRecordingStream stream = new(delayMs: 2);
        using ClientSession session = new("client-1", stream);

        const int frameCount = 20;
        const int payloadSize = 100;

        Task<bool>[] tasks = Enumerable.Range(0, frameCount)
            .Select(i =>
            {
                char ch = (char)('A' + (i % 26));
                byte[] frame = Encoding.ASCII.GetBytes(new string(ch, payloadSize));
                return session.SendFrameAsync(frame);
            })
            .ToArray();

        bool[] results = await Task.WhenAll(tasks);

        Assert.IsTrue(results.All(r => r));
        string output = Encoding.ASCII.GetString(stream.ToArray());
        Assert.AreEqual(frameCount * payloadSize, output.Length);

        // Mỗi đoạn 100 byte liên tiếp phải cùng 1 ký tự (không bị chèn giữa chừng)
        for (int i = 0; i < frameCount; i++)
        {
            string chunk = output.Substring(i * payloadSize, payloadSize);
            Assert.IsTrue(chunk.All(c => c == chunk[0]), $"Frame thứ {i} bị trộn dữ liệu: {chunk}");
        }
    }

    [TestMethod]
    public async Task SendFrameAsync_WhenOneClientFails_IsolatesErrorAndOtherClientSucceeds()
    {
        using FailingWriteStream badStream = new();
        using ClientSession badSession = new("client-bad", badStream);

        using SlowRecordingStream goodStream = new(delayMs: 1);
        using ClientSession goodSession = new("client-good", goodStream);

        string? failedClientId = null;
        badSession.WriteFailed += (id, _) => failedClientId = id;

        byte[] payload = Encoding.UTF8.GetBytes("hello");
        bool badResult = await badSession.SendFrameAsync(payload);
        bool goodResult = await goodSession.SendFrameAsync(payload);

        Assert.IsFalse(badResult);
        Assert.AreEqual("client-bad", failedClientId);
        Assert.IsFalse(badSession.IsConnected);

        Assert.IsTrue(goodResult);
        Assert.AreEqual("hello", Encoding.UTF8.GetString(goodStream.ToArray()));
    }
}
