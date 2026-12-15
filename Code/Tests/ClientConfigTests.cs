using System.Text.Json;
using UDM08.Client.Models;

namespace UDM08.Tests;

[TestClass]
public sealed class ClientConfigTests
{
    [TestMethod]
    [DataRow("", "5000")]
    [DataRow("127.1", "5000")]
    [DataRow("999.0.0.1", "5000")]
    [DataRow("127.0.0.1", "0")]
    [DataRow("127.0.0.1", "65536")]
    [DataRow("127.0.0.1", "abc")]
    [DataRow("127.0.0.1", "")]
    public void InvalidEndpointIsRejected(string ip, string port)
    {
        Assert.IsNull(ClientConfig.ParseInput(ip, port, out var error));
        Assert.IsFalse(string.IsNullOrWhiteSpace(error));
    }

    [TestMethod]
    public void ConfigRoundTripsAndRejectsCorruptFiles()
    {
        using var temp = new TempConfig();
        Assert.AreEqual(ClientConfig.Default, ClientConfig.Load(temp.Path));
        var config = ClientConfig.ParseInput(" ::1 ", " 65535 ", out var error);
        Assert.IsNotNull(config, error);
        config.Save(temp.Path);
        Assert.AreEqual(new ClientConfig("::1", 65535), ClientConfig.Load(temp.Path));
        File.WriteAllText(temp.Path, "{");
        Assert.Throws<JsonException>(() => ClientConfig.Load(temp.Path));
    }

    private sealed class TempConfig : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".json");
        public void Dispose() => File.Delete(Path);
    }
}
