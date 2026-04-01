using System;
using System.Collections.Generic;
using System.Text;
using AppWrapper.Models;
using AppWrapper.Native;

namespace AppWrapper.Services;

public class WindowTracker : IDisposable
{
    private readonly List<OverlayEntry> _overlays;
    private readonly uint _processId;
    private IntPtr _targetHwnd;
    private string _lastKnownTitle = "";
    private System.Windows.Threading.DispatcherTimer? _timer;
    private bool _disposed;
    private int _lostCount;

    public event Action? TargetLost;

    private class OverlayEntry
    {
        public LogoOverlayConfig Config { get; init; } = null!;
        public LogoOverlayWindow Window { get; init; } = null!;
        public bool Visible { get; set; }
    }

    public WindowTracker(List<(LogoOverlayConfig config, LogoOverlayWindow window)> overlays, uint processId)
    {
        _overlays = new List<OverlayEntry>();
        foreach (var (config, window) in overlays)
            _overlays.Add(new OverlayEntry { Config = config, Window = window });
        _processId = processId;
        Logger.Log($"WindowTracker 创建, processId={processId}, overlay数量={overlays.Count}");
    }

    public bool FindByProcessId(uint processId)
    {
        _targetHwnd = FindVisibleWindow(hwnd =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            return pid == processId;
        });
        if (_targetHwnd != IntPtr.Zero)
            Logger.Log($"FindByProcessId 成功: hwnd=0x{_targetHwnd:X}, title=\"{GetWindowTitle(_targetHwnd)}\"");
        return _targetHwnd != IntPtr.Zero;
    }

    public bool FindByDiff(HashSet<IntPtr> windowsBefore)
    {
        _targetHwnd = FindVisibleWindow(hwnd => !windowsBefore.Contains(hwnd));
        if (_targetHwnd != IntPtr.Zero)
        {
            NativeMethods.GetWindowThreadProcessId(_targetHwnd, out uint pid);
            Logger.Log($"FindByDiff 成功: hwnd=0x{_targetHwnd:X}, pid={pid}, title=\"{GetWindowTitle(_targetHwnd)}\"");
        }
        return _targetHwnd != IntPtr.Zero;
    }

    public bool FindByForeground(IntPtr overlayHwnd)
    {
        var fg = NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != overlayHwnd && NativeMethods.IsWindowVisible(fg))
        {
            int titleLen = NativeMethods.GetWindowTextLength(fg);
            if (titleLen > 0)
            {
                _targetHwnd = fg;
                NativeMethods.GetWindowThreadProcessId(fg, out uint pid);
                Logger.Log($"FindByForeground 成功: hwnd=0x{fg:X}, pid={pid}, title=\"{GetWindowTitle(fg)}\"");
                return true;
            }
        }
        return false;
    }

    public void LogAllWindowsForProcess(uint processId)
    {
        Logger.Log($"--- 枚举 pid={processId} 的所有窗口 ---");
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == processId)
            {
                bool visible = NativeMethods.IsWindowVisible(hwnd);
                int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                bool isTool = (exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0;
                string title = GetWindowTitle(hwnd);
                Logger.Log($"  hwnd=0x{hwnd:X}, visible={visible}, toolWin={isTool}, title=\"{title}\"");
            }
            return true;
        }, IntPtr.Zero);
        Logger.Log("--- 枚举结束 ---");
    }

    private IntPtr FindVisibleWindow(Func<IntPtr, bool> filter)
    {
        IntPtr found = IntPtr.Zero;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!filter(hwnd)) return true;
            if (!NativeMethods.IsWindowVisible(hwnd)) return true;
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return true;
            int titleLen = NativeMethods.GetWindowTextLength(hwnd);
            if (titleLen > 0)
            {
                found = hwnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public string GetTargetWindowTitle()
    {
        if (_targetHwnd == IntPtr.Zero) return "(未找到)";
        return GetWindowTitle(_targetHwnd);
    }

    private static string GetWindowTitle(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        NativeMethods.GetWindowText(hwnd, sb, 256);
        return sb.ToString();
    }

    public void StartTracking()
    {
        _lastKnownTitle = GetTargetWindowTitle();
        Logger.Log($"StartTracking: hwnd=0x{_targetHwnd:X}, title=\"{_lastKnownTitle}\"");
        foreach (var entry in _overlays)
        {
            entry.Window.Show();
            entry.Visible = true;
        }

        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(30)
        };
        _timer.Tick += (_, _) => SyncPosition();
        _timer.Start();
        SyncPosition();
    }

    private void ShowAllOverlays()
    {
        foreach (var entry in _overlays)
        {
            if (!entry.Visible) { entry.Window.Show(); entry.Visible = true; }
        }
    }

    private void HideAllOverlays()
    {
        foreach (var entry in _overlays)
        {
            if (entry.Visible) { entry.Window.Hide(); entry.Visible = false; }
        }
    }

    private void SyncPosition()
    {
        if (_disposed) return;

        if (_targetHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_targetHwnd))
        {
            _targetHwnd = IntPtr.Zero;
            bool refound = FindByProcessId(_processId);

            if (!refound && !string.IsNullOrEmpty(_lastKnownTitle))
            {
                _targetHwnd = FindVisibleWindow(hwnd => GetWindowTitle(hwnd) == _lastKnownTitle);
                if (_targetHwnd != IntPtr.Zero)
                {
                    NativeMethods.GetWindowThreadProcessId(_targetHwnd, out uint newPid);
                    Logger.Log($"按标题重新找到窗口: hwnd=0x{_targetHwnd:X}, pid={newPid}, title=\"{_lastKnownTitle}\"");
                    refound = true;
                }
            }

            if (refound)
            {
                _lostCount = 0;
                _lastKnownTitle = GetTargetWindowTitle();
            }
            else
            {
                _lostCount++;
                HideAllOverlays();
                if (_lostCount >= 100)
                {
                    Logger.Log("目标窗口持续 3 秒未找到，触发 TargetLost");
                    _timer?.Stop();
                    TargetLost?.Invoke();
                }
                else if (_lostCount == 1)
                {
                    Logger.Log($"SyncPosition: 窗口失效, 开始重新查找 (pid={_processId}, title=\"{_lastKnownTitle}\")");
                    LogAllWindowsForProcess(_processId);
                }
                return;
            }
        }

        if (NativeMethods.IsIconic(_targetHwnd))
        {
            HideAllOverlays();
            return;
        }

        // 用 DWM 获取窗口真实可见边框
        var rect = new NativeMethods.RECT();
        int hr = NativeMethods.DwmGetWindowAttribute(
            _targetHwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
            out rect, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.RECT>());
        if (hr != 0)
            NativeMethods.GetWindowRect(_targetHwnd, out rect);

        ShowAllOverlays();

        foreach (var entry in _overlays)
        {
            int x = rect.Left + entry.Config.MarginLeft;
            int y = rect.Top + entry.Config.MarginTop;
            entry.Window.SetPositionAndSize(x, y, entry.Config.Width, entry.Config.Height);
        }
    }

    public static HashSet<IntPtr> SnapshotAllWindows()
    {
        var set = new HashSet<IntPtr>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            set.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        Logger.Log($"SnapshotAllWindows: 快照了 {set.Count} 个窗口句柄");
        return set;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer?.Stop();
        Logger.Log("WindowTracker 已释放");
    }
}