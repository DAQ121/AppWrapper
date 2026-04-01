using System;
using System.Diagnostics;

namespace AppWrapper.Services;

/// <summary>
/// 管理目标 EXE 进程的启动和生命周期
/// </summary>
public class ProcessLauncher : IDisposable
{
    private Process? _process;
    private bool _disposed;

    public event Action? ProcessExited;

    /// <summary>
    /// 目标进程的 ID
    /// </summary>
    public uint ProcessId => _process != null ? (uint)_process.Id : 0;

    /// <summary>
    /// 启动目标 EXE
    /// </summary>
    public bool Launch(string exePath, string args = "")
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = args,
                UseShellExecute = true
            };

            _process = Process.Start(startInfo);

            if (_process == null)
                return false;

            _process.EnableRaisingEvents = true;
            _process.Exited += (_, _) => ProcessExited?.Invoke();

            return true;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"无法启动目标程序：\n{exePath}\n\n错误：{ex.Message}",
                "AppWrapper 错误",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            return false;
        }
    }

    /// <summary>
    /// 等待进程准备好接收输入（窗口出现）
    /// </summary>
    public bool WaitForInputIdle(int timeoutMs = 10000)
    {
        try
        {
            return _process?.WaitForInputIdle(timeoutMs) ?? false;
        }
        catch
        {
            // 有些进程不支持 WaitForInputIdle
            return true;
        }
    }

    /// <summary>
    /// 检查进程是否仍在运行
    /// </summary>
    public bool IsRunning => _process != null && !_process.HasExited;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _process?.Dispose();
    }
}
