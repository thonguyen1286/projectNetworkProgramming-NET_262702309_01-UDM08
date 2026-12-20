using System.Windows;
using Server.Models;
using Server.Networking;

namespace Server;

public partial class MainWindow : Window
{
    private readonly TcpServerListener _server = new();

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
    }

    private void BtnToggleServer_Click(object sender, RoutedEventArgs e)
    {
        if (_server.IsRunning)
        {
            _server.Stop();
            BtnToggleServer.Content = "Start Server";
            TxtIp.IsEnabled = true;
            TxtPort.IsEnabled = true;
            return;
        }

        if (!int.TryParse(TxtPort.Text.Trim(), out int port))
        {
            TxtStatus.Text = "Trạng thái: Lỗi cấu hình - Port phải là số nguyên.";
            return;
        }

        if (_server.Start(TxtIp.Text, port, out string error))
        {
            BtnToggleServer.Content = "Stop Server";
            TxtIp.IsEnabled = false;
            TxtPort.IsEnabled = false;
        }
        else
        {
            MessageBox.Show(error, "Lỗi khởi động Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _server.Stop();
        base.OnClosed(e);
    }
}