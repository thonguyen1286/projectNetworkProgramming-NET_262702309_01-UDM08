using System.IO;
using System.Text.Json;

namespace Server.Models;

public class ServerConfig
{
    public string IpAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 5000;

    public static ServerConfig Load(string filePath = "server.config.json")
    {
        if (!File.Exists(filePath))
        {
            var defaultConfig = new ServerConfig();
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(filePath, JsonSerializer.Serialize(defaultConfig, options));
            return defaultConfig;
        }

        try
        {
            string json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<ServerConfig>(json) ?? new ServerConfig();
        }
        catch
        {
            // Trả về Port = -1 nếu file JSON bị sai cú pháp để lớp mạng báo lỗi
            return new ServerConfig { IpAddress = "", Port = -1 };
        }
    }
}