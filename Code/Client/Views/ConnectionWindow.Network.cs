using UDM08.Client.Services;

namespace UDM08.Client.Views;

public partial class ConnectionWindow
{
    private readonly IChatClientService service = new TcpChatService();

    partial void ConfigureTransport()
    {
        connect = config => service.ConnectAsync(config.IpAddress, config.Port);
        disconnect = service.DisconnectAsync;
        service.ConnectionLost += OnConnectionLost;
        Closed += async (_, _) =>
        {
            service.ConnectionLost -= OnConnectionLost;
            await service.DisposeAsync();
        };
    }

    private void OnConnectionLost(Exception error)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (!IsLoaded || service.IsConnected || currentState == State.Disconnecting) return;
            SetState(State.Disconnected);
            ShowError("Đã mất kết nối với máy chủ. Hãy kết nối lại.");
        });
    }
}
