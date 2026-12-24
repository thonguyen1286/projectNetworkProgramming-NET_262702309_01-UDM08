using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using Server.Models;
using Server.Networking;

namespace Server;

public partial class MainWindow : Window
{
    private readonly TcpServerListener _server = new();
    private readonly ObservableCollection<OnlineClientInfo> _onlineClients = [];
    private int _connectedClientCount;

    public MainWindow()
    {
        InitializeComponent();

        DgOnlineClients.ItemsSource = _onlineClients;

        ServerConfig config = ServerConfig.Load();
        TxtIp.Text = config.IpAddress;
        TxtPort.Text = config.Port.ToString();

        _server.StatusChanged += message =>
        {
            Dispatcher.InvokeAsync(() => TxtStatus.Text = $"Trạng thái: {message}");
        };

        UpdateServerVisualState(false, "Chưa mở");
    }

    private void BtnToggleServer_Click(object sender, RoutedEventArgs e)
    {
        if (_server.IsRunning)
        {
            _server.Stop();
            BtnToggleServer.Content = "Start Server";
            TxtIp.IsEnabled = true;
            TxtPort.IsEnabled = true;
            ClearOnlineClients();
            UpdateServerVisualState(false, "Đã dừng");
            return;
        }

        if (!int.TryParse(TxtPort.Text.Trim(), out int port))
        {
            TxtStatus.Text = "Trạng thái: Lỗi cấu hình - Port phải là số nguyên.";
            UpdateServerVisualState(false, "Cấu hình không hợp lệ");
            return;
        }

        string ip = TxtIp.Text.Trim();
        if (_server.Start(ip, port, out string error))
        {
            BtnToggleServer.Content = "Stop Server";
            TxtIp.IsEnabled = false;
            TxtPort.IsEnabled = false;
            UpdateServerVisualState(true, $"{ip}:{port}");
        }
        else
        {
            UpdateServerVisualState(false, "Chưa mở");
            MessageBox.Show(error, "Lỗi khởi động Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Thêm hoặc cập nhật thông tin Client online trên giao diện (sẵn sàng nối với SCRUM-38).
    /// </summary>
    public void AddOrUpdateOnlineClient(OnlineClientInfo client)
    {
        Dispatcher.InvokeAsync(() =>
        {
            OnlineClientInfo? existing = _onlineClients.FirstOrDefault(c => c.Endpoint == client.Endpoint);
            if (existing != null)
            {
                existing.DisplayName = client.DisplayName;
                existing.Status = client.Status;
                DgOnlineClients.Items.Refresh();
            }
            else
            {
                _onlineClients.Add(client);
            }

            UpdateClientCount(_onlineClients.Count);
        });
    }

    /// <summary>
    /// Xóa Client khỏi bảng khi ngắt kết nối (sẵn sàng nối với SCRUM-38).
    /// </summary>
    public void RemoveOnlineClient(string endpoint)
    {
        Dispatcher.InvokeAsync(() =>
        {
            OnlineClientInfo? existing = _onlineClients.FirstOrDefault(c => c.Endpoint == endpoint);
            if (existing != null)
            {
                _onlineClients.Remove(existing);
                UpdateClientCount(_onlineClients.Count);
            }
        });
    }

    private void ClearOnlineClients()
    {
        _onlineClients.Clear();
        UpdateClientCount(0);
    }

    private void UpdateServerVisualState(bool isRunning, string endpointText)
    {
        StatusDot.Fill = isRunning
            ? new SolidColorBrush(Color.FromRgb(16, 185, 129))   // Xanh lá khi đang chạy
            : new SolidColorBrush(Color.FromRgb(156, 163, 175)); // Xám khi đã dừng
        TxtEndpoint.Text = $"Địa chỉ lắng nghe: {endpointText}";
    }

    private void UpdateClientCount(int count)
    {
        _connectedClientCount = count;
        TxtClientCount.Text = count.ToString();
    }

    protected override void OnClosed(EventArgs e)
    {
        _server.Stop();
        base.OnClosed(e);
    }
}