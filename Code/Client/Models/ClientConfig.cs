using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace UDM08.Client.Models;

public sealed record ClientConfig(string IpAddress, int Port)
{
    public static ClientConfig Default { get; } = new("127.0.0.1", 5000);

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UDM08", "Client", "client.config.json");

    public static ClientConfig Load(string path)
    {
        if (!File.Exists(path)) return Default;

        var config = JsonSerializer.Deserialize<ClientConfig>(File.ReadAllText(path));
        if (config is null || !IsValidIp(config.IpAddress) ||
            config.Port is < 1 or > 65535)
            throw new JsonException("Cấu hình Client không hợp lệ.");

        return config;
    }

    private static bool IsValidIp(string? ip) =>
        IPAddress.TryParse(ip, out var address) &&
        (address.AddressFamily != AddressFamily.InterNetwork || address.ToString() == ip);

    public static ClientConfig? ParseInput(string ip, string port, out string error)
    {
        ip = ip.Trim();
        if (!IsValidIp(ip))
        {
            error = "Địa chỉ IP không hợp lệ. Ví dụ 127.0.0.1 hoặc ::1.";
            return null;
        }
        if (!int.TryParse(port.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int value)
            || value is < 1 or > 65535)
        {
            error = "Cổng phải là số nguyên từ 1 đến 65535.";
            return null;
        }
        error = "";
        return new ClientConfig(ip, value);
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
