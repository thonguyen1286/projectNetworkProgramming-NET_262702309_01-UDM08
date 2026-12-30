using System.IO;
using System.Net.Sockets;

namespace Server.Networking;

public sealed class ClientSession : IDisposable
{
    private readonly Stream _stream;
    private readonly TcpClient? _client;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _disposed;

    public string ClientId { get; }
    public bool IsConnected => Volatile.Read(ref _disposed) == 0 && (_client == null || _client.Connected);

    public ClientSession(string clientId, TcpClient client)
        : this(clientId, client.GetStream(), client)
    {
    }

    // Constructor nhận Stream trực tiếp để dễ viết unit test mà không cần mở socket thật
    public ClientSession(string clientId, Stream stream, TcpClient? client = null)
    {
        ClientId = clientId;
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _client = client;
    }

    public async Task<bool> SendFrameAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return false;

        bool lockAcquired = false;
        try
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            lockAcquired = true;

            if (Volatile.Read(ref _disposed) != 0)
                return false;

            await _stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            if (lockAcquired)
                _writeLock.Release();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        try { _stream.Dispose(); } catch { }
        try { _client?.Dispose(); } catch { }
        _writeLock.Dispose();
    }
}