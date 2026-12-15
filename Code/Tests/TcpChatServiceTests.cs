using System.Net;
using System.Net.Sockets;
using UDM08.Client.Services;

namespace UDM08.Tests;

[TestClass]
public class TcpChatServiceTests
{
    private static TcpListener StartServer()
    {
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        return server;
    }

    private static int Port(TcpListener server) => ((IPEndPoint)server.LocalEndpoint).Port;

    [TestMethod]
    public async Task Disconnect_AllowsReconnect()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        for (int i = 0; i < 2; i++)
        {
            await service.ConnectAsync("127.0.0.1", Port(server));
            using var peer = await server.AcceptTcpClientAsync();
            Assert.IsTrue(service.IsConnected);
            await service.DisconnectAsync();
            Assert.IsFalse(service.IsConnected);
            Assert.AreEqual(0, await peer.GetStream().ReadAsync(new byte[1]).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(3)));
        }
    }

    [TestMethod]
    public async Task Connect_Cancelled_DoesNotKeepSession()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.ConnectAsync("127.0.0.1", Port(server), new CancellationToken(true)));
        Assert.IsFalse(service.IsConnected);
        await service.ConnectAsync("127.0.0.1", Port(server));
        Assert.IsTrue(service.IsConnected);
    }
}
