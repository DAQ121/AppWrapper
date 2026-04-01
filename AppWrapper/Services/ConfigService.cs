using System;
using System.IO;
using System.Text.Json;
using AppWrapper.Models;

namespace AppWrapper.Services;

public static class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static AppConfig Load()
    {
        var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");

        if (!File.Exists(configPath))
        {
            var defaultConfig = new AppConfig();
            var json = JsonSerializer.Serialize(defaultConfig, JsonOptions);
            File.WriteAllText(configPath, json);
            return defaultConfig;
        }

        var content = File.ReadAllText(configPath);
        return JsonSerializer.Deserialize<AppConfig>(content, JsonOptions) ?? new AppConfig();
    }
}
