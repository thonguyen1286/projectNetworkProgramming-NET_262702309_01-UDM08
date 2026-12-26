using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Client.Services;

public sealed class TcpChatService : IChatClientService
{
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(5);
    private readonly object gate = new();
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private readonly PendingRequests pending = new();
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
        lock (gate) socket = GetConnectedClient();
        await WriteAsync(socket, packet, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gửi một lần và chờ phản hồi tối đa 5 giây sau khi ghi xong frame.
    /// Quá hạn không đồng nghĩa với gửi thất bại nên không tự gửi lại.
    /// </summary>
    public async Task<MessageSendResult> SendMessageAsync(
        SendMessageDto message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();
        var packet = ChatEnvelope.Create(PacketType.SendMessage, message);
        TcpClient socket;
        Task<ChatEnvelope> response;
        lock (gate)
        {
            socket = GetConnectedClient();
            // Đăng ký trước khi ghi để không bỏ lỡ phản hồi đến ngay lập tức.
            response = pending.Register(packet.RequestId);
        }

        try
        {
            await WriteAsync(socket, packet, cancellationToken).ConfigureAwait(false);
            var reply = await response.WaitAsync(ResponseTimeout, cancellationToken).ConfigureAwait(false);
            return new MessageSendResult(packet.RequestId, reply);
        }
        catch (TimeoutException)
        {
            return new MessageSendResult(packet.RequestId, null);
        }
        catch (OperationCanceledException ex) when (response.IsCanceled && !cancellationToken.IsCancellationRequested)
        {
            throw new IOException("Kết nối đã đóng khi đang chờ phản hồi.", ex);
        }
        finally
        {
            pending.Cancel(packet.RequestId);
        }
    }

    private TcpClient GetConnectedClient() =>
        connected && client != null ? client : throw new InvalidOperationException("Chưa kết nối.");

    private async Task WriteAsync(TcpClient socket, ChatEnvelope packet, CancellationToken cancellationToken)
    {
        var stream = socket.GetStream();
        byte[] frame = FrameWriter.BuildFrame(packet);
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
            if (Close(socket)) Notify(ConnectionLost, ex);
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
                var packet = await ClientFrameReader.ReadAsync(stream).ConfigureAwait(false);
                if (packet == null) continue;
                lock (gate)
                {
                    if (socket != client) return;
                    pending.TryComplete(packet);
                }
                Dispatch(packet);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException
            or InvalidDataException or System.Text.Json.JsonException or ProtocolException)
        {
            if (Close(socket)) Notify(ConnectionLost, ex);
        }
    }

    // Một hàm xử lý lỗi không được làm gián đoạn các hàm còn lại hay đóng socket.
    private static void Notify<T>(Action<T>? handlers, T value)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                handler(value);
            }
            catch (Exception ex)
            {
                Trace.TraceError("Lỗi xử lý sự kiện {0}: {1}", handler.Method.Name, ex);
            }
        }
    }

    // Sự kiện được phát trên luồng nhận. View dùng Dispatcher khi cập nhật WPF.
    private void Dispatch(ChatEnvelope packet)
    {
        Notify(PacketReceived, packet);
        switch (packet.Type)
        {
            case PacketType.MessageReceived:
                Notify(MessageReceived, packet);
                break;
            case PacketType.MessageAccepted:
            case PacketType.Error:
                Notify(ResponseReceived, packet);
                break;
            case PacketType.UserListChanged:
                Notify(UserListChanged, packet);
                break;
            case PacketType.TypingIndicator:
                Notify(TypingReceived, packet);
                break;
            case PacketType.Welcome:
            case PacketType.Goodbye:
            case PacketType.Ping:
            case PacketType.Pong:
                Notify(SessionPacketReceived, packet);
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
            pending.CancelAll();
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
