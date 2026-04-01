using System.Collections.Generic;

namespace AppWrapper.ConfigTool.Models;

public class AppConfig
{
    public string TargetExePath { get; set; } = "";
    public string TargetExeArgs { get; set; } = "";
    public SplashConfig Splash { get; set; } = new();
    public List<LogoOverlayConfig> LogoOverlays { get; set; } = new();

    /// <summary>
    /// 向后兼容：旧配置中的单个 logoOverlay 字段
    /// </summary>
    public LogoOverlayConfig? LogoOverlay
    {
        set
        {
            if (value != null && LogoOverlays.Count == 0)
                LogoOverlays.Add(value);
        }
    }
}

public class SplashConfig
{
    public string ImagePath { get; set; } = "Assets/splash.png";
    public double DurationSeconds { get; set; } = 3.0;
    public double FadeOutSeconds { get; set; } = 0.5;
}

public class LogoOverlayConfig
{
    public string ImagePath { get; set; } = "Assets/logo.png";
    public int Width { get; set; } = 150;
    public int Height { get; set; } = 50;
    public int MarginLeft { get; set; } = 2;
    public int MarginTop { get; set; } = 2;
    public string BackgroundColor { get; set; } = "#FFFFFF";
}
