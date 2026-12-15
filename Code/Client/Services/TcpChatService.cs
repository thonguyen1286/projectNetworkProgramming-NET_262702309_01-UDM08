using System.IO;
using System.Net;
using System.Net.Sockets;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Client.Services;

public sealed class TcpChatService : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private Task receiver = Task.CompletedTask;
    private TcpClient? client;
    private bool connected;

    public event Action<ChatEnvelope>? PacketReceived;
    public event Action<ChatEnvelope>? MessageReceived;
    public event Action<ChatEnvelope>? ResponseReceived;
    public event Action<ChatEnvelope>? UserListChanged;
    public event Action<ChatEnvelope>? TypingReceived;
    public event Action<ChatEnvelope>? SessionPacketReceived;
    public event Action<Exception>? ConnectionLost;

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
                receiver = Task.Run(() => ReceiveLoopAsync(socket));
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

    public async Task SendAsync(ChatEnvelope packet, CancellationToken cancellationToken = default)
    {
        TcpClient socket;
        NetworkStream stream;
        lock (gate)
        {
            if (!connected || client == null) throw new InvalidOperationException("Chưa kết nối.");
            socket = client;
            stream = socket.GetStream();
        }

        byte[] frame = ClientFrameCodec.Encode(packet);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProtocolConstants.WriteTimeoutMs);
        await writeLock.WaitAsync(timeout.Token).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(frame, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            // Nếu chỉ gửi được một phần frame thì không thể dùng tiếp luồng này.
            if (Close(socket)) ConnectionLost?.Invoke(ex);
            throw;
        }
        finally
        {
            writeLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(TcpClient socket)
    {
        try
        {
            var stream = socket.GetStream();
            while (true)
            {
                var packet = await ClientFrameCodec.ReadAsync(stream).ConfigureAwait(false);
                lock (gate)
                {
                    if (socket != client) return;
                }
                Dispatch(packet);
            }
        }
        catch (Exception ex)
        {
            // Cả lỗi đọc lẫn lỗi xử lý sự kiện đều kết thúc vòng nhận của phiên này.
            if (Close(socket)) ConnectionLost?.Invoke(ex);
        }
    }

    // Sự kiện được phát trên luồng nhận. View dùng Dispatcher khi cập nhật WPF.
    private void Dispatch(ChatEnvelope packet)
    {
        PacketReceived?.Invoke(packet);
        switch (packet.Type)
        {
            case PacketType.MessageReceived:
                MessageReceived?.Invoke(packet);
                break;
            case PacketType.MessageAccepted:
            case PacketType.Error:
                ResponseReceived?.Invoke(packet);
                break;
            case PacketType.UserListChanged:
                UserListChanged?.Invoke(packet);
                break;
            case PacketType.TypingIndicator:
                TypingReceived?.Invoke(packet);
                break;
            case PacketType.Welcome:
            case PacketType.Goodbye:
            case PacketType.Ping:
            case PacketType.Pong:
                SessionPacketReceived?.Invoke(packet);
                break;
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
        Task pending;
        lock (gate)
        {
            socket = client;
            pending = receiver;
        }
        if (socket != null) Close(socket);
        return pending;
    }

    public ValueTask DisposeAsync() => new(DisconnectAsync());
}
