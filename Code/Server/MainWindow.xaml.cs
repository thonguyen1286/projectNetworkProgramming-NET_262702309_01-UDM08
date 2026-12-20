using System.Windows;
using System.Windows.Media;
using Server.Models;
using Server.Networking;

namespace Server;

public partial class MainWindow : Window
{
    private readonly TcpServerListener _server = new();
    private int _connectedClientCount;

    public MainWindow()
    {
        InitializeComponent();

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
            _connectedClientCount = 0;
            UpdateClientCount(_connectedClientCount);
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