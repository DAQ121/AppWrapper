using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using AppWrapper.Models;
using AppWrapper.Services;

namespace AppWrapper;

public partial class App : Application
{
    private AppConfig _config = null!;
    private ProcessLauncher _launcher = null!;
    private WindowTracker? _tracker;
    private List<(LogoOverlayConfig config, LogoOverlayWindow window)> _overlays = new();
    private SplashWindow? _splashWindow;
    private DispatcherTimer? _windowFindTimer;
    private HashSet<IntPtr>? _windowsBefore;
    private int _findAttempts;

    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show($"程序发生错误：\n\n{e.Exception}", "AppWrapper - 错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }

    private void OnStartup(object sender, StartupEventArgs e)
    {
        Logger.Init();
        _config = ConfigService.Load();
        Logger.Log($"配置加载完成, targetExe={_config.TargetExePath}, logo数量={_config.LogoOverlays.Count}");

        if (string.IsNullOrWhiteSpace(_config.TargetExePath) ||
            !File.Exists(_config.TargetExePath))
        {
            MessageBox.Show(
                $"请在 config.json 中配置正确的目标程序路径。\n\n当前路径：{_config.TargetExePath}\n\n配置文件位置：{Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json")}",
                "AppWrapper - 配置错误",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        // 1. 显示启动画面
        _splashWindow = new SplashWindow(_config.Splash);
        _splashWindow.Show();

        // 2. 快照当前所有窗口（启动前）
        _windowsBefore = WindowTracker.SnapshotAllWindows();

        // 3. 启动目标进程
        _launcher = new ProcessLauncher();
        _launcher.ProcessExited += OnTargetProcessExited;

        if (!_launcher.Launch(_config.TargetExePath, _config.TargetExeArgs))
        {
            Logger.Log("目标进程启动失败");
            _splashWindow.Close();
            Shutdown();
            return;
        }
        Logger.Log($"目标进程已启动, pid={_launcher.ProcessId}, isRunning={_launcher.IsRunning}");

        // 4. 为每个 logo 配置创建覆盖层窗口
        _overlays = _config.LogoOverlays
            .Select(cfg => (cfg, new LogoOverlayWindow(cfg)))
            .ToList();

        // 5. 延迟 2 秒后开始查找目标窗口（splash 还在显示，logo 在其下方就位）
        _findAttempts = 0;
        _windowFindTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _windowFindTimer.Tick += OnWindowFindTimerTick;

        var delayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        delayTimer.Tick += (_, _) =>
        {
            delayTimer.Stop();
            Logger.Log("延迟结束，开始查找目标窗口");
            _windowFindTimer!.Start();
        };
        delayTimer.Start();

        // 6. 启动画面独立淡出（与窗口查找并行）
        var splashTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_config.Splash.DurationSeconds)
        };
        splashTimer.Tick += (_, _) =>
        {
            splashTimer.Stop();
            _splashWindow?.StartFadeOut();
            _splashWindow = null;
        };
        splashTimer.Start();
    }

    private void OnWindowFindTimerTick(object? sender, EventArgs e)
    {
        _findAttempts++;

        if (!_launcher.IsRunning)
        {
            Logger.Log($"目标进程已退出, findAttempts={_findAttempts}");
            _windowFindTimer?.Stop();
            Cleanup();
            Shutdown();
            return;
        }

        Logger.Log($"查找窗口第 {_findAttempts} 次, pid={_launcher.ProcessId}");

        var tracker = new WindowTracker(_overlays, _launcher.ProcessId);

        if (_findAttempts % 5 == 1)
            tracker.LogAllWindowsForProcess(_launcher.ProcessId);

        bool found = false;

        if (_windowsBefore != null)
            found = tracker.FindByDiff(_windowsBefore);

        if (!found)
            found = tracker.FindByProcessId(_launcher.ProcessId);

        if (!found && _findAttempts > 10)
        {
            var firstOverlayHwnd = _overlays.Count > 0
                ? new WindowInteropHelper(_overlays[0].window).EnsureHandle()
                : IntPtr.Zero;
            found = tracker.FindByForeground(firstOverlayHwnd);
        }

        if (found)
        {
            _windowFindTimer?.Stop();
            _tracker = tracker;
            _tracker.TargetLost += OnTargetLost;

            var title = _tracker.GetTargetWindowTitle();
            Logger.Log($"已锁定窗口: \"{title}\", 开始跟踪");

            _tracker.StartTracking();

            // splash 还在显示时，把它拉回最顶层（在 overlay 之上）
            _splashWindow?.EnsureTopmost();
        }
        else
        {
            tracker.Dispose();

            if (_findAttempts > 60)
            {
                Logger.Log("超过30秒未找到窗口，放弃");
                _windowFindTimer?.Stop();
                MessageBox.Show("未能找到目标程序窗口。", "AppWrapper", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void OnTargetProcessExited()
    {
        Dispatcher.Invoke(() =>
        {
            Logger.Log("目标进程退出事件触发, 关闭 AppWrapper");
            Cleanup();
            Shutdown();
        });
    }

    private void OnTargetLost()
    {
        Dispatcher.Invoke(() =>
        {
            Logger.Log("TargetLost 事件触发, 目标窗口已消失, 关闭 AppWrapper");
            Cleanup();
            Shutdown();
        });
    }

    private void Cleanup()
    {
        _windowFindTimer?.Stop();
        _tracker?.Dispose();
        _launcher?.Dispose();

        try { _splashWindow?.Close(); } catch { }
        foreach (var (_, window) in _overlays)
        {
            try { window.Close(); } catch { }
        }
    }
}