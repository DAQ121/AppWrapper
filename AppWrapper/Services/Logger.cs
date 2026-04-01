using System;
using System.IO;

namespace AppWrapper.Services;

/// <summary>
/// 简单的文件日志，输出到 exe 同目录的 appwrapper.log
/// </summary>
public static class Logger
{
    private static readonly string LogPath = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory, "appwrapper.log");

    private static readonly object Lock = new();

    public static void Log(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
        lock (Lock)
        {
            File.AppendAllText(LogPath, line + Environment.NewLine);
        }
    }

    public static void Init()
    {
        try { File.WriteAllText(LogPath, $"=== AppWrapper 启动 {DateTime.Now:yyyy-MM-dd HH:mm:ss} ==={Environment.NewLine}"); }
        catch { }
    }
}
