using System.Net;
using System.Net.Sockets;
using UDM08.Shared.Protocol;

namespace UDM08.Client.Services;

public sealed class TcpChatService : IAsyncDisposable
{
    private readonly object gate = new();
    private TcpClient? client;
    private bool connected;

    public bool IsConnected
    {
        get { lock (gate) return connected; }
    }

    public async Task ConnectAsync(string ip, int port, CancellationToken cancellationToken = default)
    {
        var address = IPAddress.Parse(ip);
        TcpClient socket;
        lock (gate)
        {
            if (client != null) throw new InvalidOperationException("Client đang kết nối hoặc đã kết nối.");
            client = socket = new TcpClient(address.AddressFamily);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProtocolConstants.HandshakeTimeoutMs);
        try
        {
            await socket.ConnectAsync(address, port, timeout.Token).ConfigureAwait(false);
            lock (gate)
            {
                if (client != socket) throw new OperationCanceledException();
                connected = true;
            }
        }
        catch (Exception ex)
        {
            bool closed = !Close(socket);
            if (closed || cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException("Đã hủy kết nối.", ex, cancellationToken);
            if (timeout.IsCancellationRequested)
                throw new TimeoutException("Quá thời gian kết nối máy chủ.", ex);
            throw;
        }
    }

    // Chỉ đóng phiên tương ứng, kể cả khi người dùng vừa kết nối lại.
    private bool Close(TcpClient socket)
    {
        lock (gate)
        {
            if (client != socket) return false;
            connected = false;
            client = null;
        }
        socket.Dispose();
        return true;
    }

    public Task DisconnectAsync()
    {
        TcpClient? socket;
        lock (gate) socket = client;
        if (socket != null) Close(socket);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => new(DisconnectAsync());
}
