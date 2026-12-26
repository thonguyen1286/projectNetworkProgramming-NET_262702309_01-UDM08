using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using UDM08.Client.Models;
using UDM08.Client.ViewModels;

namespace UDM08.Client.Views;

public partial class ConnectionWindow : Window
{
    private enum State { Disconnected, Connecting, Connected, Disconnecting }
    private State currentState;
    private Window? sessionWindow;
    private Func<ClientConfig, Task>? connect = null;
    private Func<Task>? disconnect = null;

    public ConnectionWindow()
    {
        InitializeComponent();
        ConfigureTransport();
        SetState(State.Disconnected);
        var config = ClientConfig.Default;
        try
        {
            config = ClientConfig.Load(ClientConfig.FilePath);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            ShowError("Không đọc được cấu hình. Đang dùng địa chỉ mặc định.");
        }

        IpBox.Text = config.IpAddress;
        PortBox.Text = config.Port.ToString();
    }

    partial void ConfigureTransport();

    private void SetState(State state)
    {
        currentState = state;
        bool idle = state == State.Disconnected;
        IpBox.IsEnabled = PortBox.IsEnabled = SaveButton.IsEnabled = idle;
        ConnectButton.IsEnabled = idle && connect != null;
        DisconnectButton.IsEnabled = state == State.Connected;
        PreviewButton.IsEnabled = idle || state == State.Connected;
        StatusText.Text = state switch
        {
            State.Connecting => "Đang kết nối…",
            State.Connected => "Đã kết nối",
            State.Disconnecting => "Đang ngắt kết nối…",
            _ => "Chưa kết nối"
        };
        if (idle) sessionWindow?.Close();
    }

    private void Preview_Click(object sender, RoutedEventArgs e) => OpenProfile();

    private void OpenProfile(bool live = false)
    {
        var profile = new ProfileSetupWindow { Owner = this };
        var model = (ProfileSetupViewModel)profile.DataContext;
        model.ProfileConfirmed += (_, _) => profile.DialogResult = true;
        sessionWindow = profile;
        try
        {
            if (profile.ShowDialog() != true || profile.ConfirmedProfile is not { } user) return;
            using var chat = live ? new ChatViewModel(service, Dispatcher) : new ChatViewModel();
            sessionWindow = new MainWindow(chat)
            {
                Owner = this,
                Title = $"UDM08 Chat – {user.DisplayName}" + (live ? "" : " (dữ liệu mẫu)")
            };
            if (live) sessionWindow.Loaded += async (_, _) => await chat.StartAsync(user);
            sessionWindow.ShowDialog();
        }
        finally
        {
            sessionWindow = null;
        }
    }

    private void ShowError(string message)
    {
        Feedback.Foreground = Brushes.Firebrick;
        Feedback.Text = message;
    }

    private ClientConfig? SaveConfig()
    {
        Feedback.Text = "";
        var config = ClientConfig.ParseInput(IpBox.Text, PortBox.Text, out string error);
        if (config is null)
        {
            ShowError(error);
            return null;
        }
        try
        {
            config.Save(ClientConfig.FilePath);
            return config;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("Không lưu được cấu hình. Hãy kiểm tra quyền ghi.");
            return null;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (SaveConfig() is null) return;
        Feedback.Foreground = Brushes.DarkGreen;
        Feedback.Text = "Đã lưu địa chỉ IP và cổng.";
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (connect is null || SaveConfig() is not { } config) return;
        SetState(State.Connecting);
        try
        {
            await connect(config);
            if (currentState != State.Connecting || !IsLoaded) return;
            SetState(State.Connected);
            OpenProfile(live: true);
            if (currentState == State.Connected) await EndSessionAsync();
        }
        catch (Exception ex) when (ex is SocketException or IOException or TimeoutException or OperationCanceledException)
        {
            SetState(State.Disconnected);
            ShowError(ex is TimeoutException ? "Kết nối quá hạn sau 5 giây." :
                "Không thể kết nối. Hãy kiểm tra IP, cổng và trạng thái máy chủ.");
        }
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e) => await EndSessionAsync();

    private async Task EndSessionAsync()
    {
        if (disconnect is null) return;
        SetState(State.Disconnecting);
        await disconnect();
        SetState(State.Disconnected);
    }
}
