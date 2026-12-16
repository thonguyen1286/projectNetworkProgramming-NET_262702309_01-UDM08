using System.Net;
using System.Net.Sockets;

namespace Server.Networking;

public class TcpServerListener
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public bool IsRunning { get; private set; }
    public event Action<string>? StatusChanged;

    public bool Start(string ipText, int port, out string errorMessage)
    {
        errorMessage = string.Empty;

        if (IsRunning)
        {
            errorMessage = "Server đang chạy.";
            return false;
        }

        if (!ValidateIpAndPort(ipText, port, out IPAddress? ipAddress, out errorMessage))
        {
            StatusChanged?.Invoke($"Lỗi cấu hình: {errorMessage}");
            return false;
        }

        try
        {
            _listener = new TcpListener(ipAddress!, port);
            _listener.Start();

            _cts = new CancellationTokenSource();
            IsRunning = true;
            StatusChanged?.Invoke($"Đang lắng nghe tại {ipAddress}:{port}");

            _ = AcceptClientsLoopAsync(_cts.Token);
            return true;
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            Cleanup();
            errorMessage = $"Port {port} đang bị ứng dụng khác chiếm dụng. Vui lòng đổi port khác.";
            StatusChanged?.Invoke(errorMessage);
            return false;
        }
        catch (SocketException ex)
        {
            Cleanup();
            errorMessage = $"Lỗi mạng khi mở port {port}: {ex.Message}";
            StatusChanged?.Invoke(errorMessage);
            return false;
        }
        catch (Exception ex)
        {
            Cleanup();
            errorMessage = $"Không thể khởi động Server: {ex.Message}";
            StatusChanged?.Invoke(errorMessage);
            return false;
        }
    }

    public void Stop()
    {
        if (!IsRunning) return;
        Cleanup();
        StatusChanged?.Invoke("Server đã dừng.");
    }

    private static bool ValidateIpAndPort(string ipText, int port, out IPAddress? ipAddress, out string errorMessage)
    {
        ipAddress = null;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(ipText) || !IPAddress.TryParse(ipText.Trim(), out ipAddress))
        {
            errorMessage = $"Địa chỉ IP '{ipText}' không hợp lệ.";
            return false;
        }

        if (port < 1 || port > 65535)
        {
            errorMessage = $"Port {port} không hợp lệ (chỉ nhận giá trị từ 1 đến 65535).";
            return false;
        }

        return true;
    }

    private async Task AcceptClientsLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && _listener != null)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(token);
                string endpoint = client.Client.RemoteEndPoint?.ToString() ?? "Unknown";
                StatusChanged?.Invoke($"Có kết nối mới từ {endpoint}");
                client.Dispose();
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Lỗi tiếp nhận kết nối: {ex.Message}");
        }
    }

    private void Cleanup()
    {
        IsRunning = false;
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        _cts?.Dispose();
        _cts = null;
        _listener = null;
    }
}