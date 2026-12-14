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

        IPAddress ipAddress = IPAddress.Parse(ipText.Trim());
        _listener = new TcpListener(ipAddress, port);
        _listener.Start();

        _cts = new CancellationTokenSource();
        IsRunning = true;
        StatusChanged?.Invoke($"Đang lắng nghe tại {ipAddress}:{port}");

        _ = AcceptClientsLoopAsync(_cts.Token);
        return true;
    }

    public void Stop()
    {
        if (!IsRunning) return;
        Cleanup();
        StatusChanged?.Invoke("Server đã dừng.");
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

                // Tạm đóng socket ở bước này; phần quản lý phiên sẽ làm ở SCRUM-38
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