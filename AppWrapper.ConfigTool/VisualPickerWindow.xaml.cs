using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using AppWrapper.ConfigTool.Native;

namespace AppWrapper.ConfigTool;

/// <summary>
/// 可视化定位窗口：启动目标程序，在其上显示可拖拽的红色半透明矩形，
/// 用户拖到合适位置后点确认，返回相对于目标窗口客户区的坐标。
/// </summary>
public partial class VisualPickerWindow : Window
{
    private readonly string _exePath;
    private readonly string _exeArgs;
    private Process? _process;
    private IntPtr _targetHwnd;
    private OverlayRectWindow? _overlayRect;
    private DispatcherTimer? _pollTimer;

    public int ResultOffsetX { get; private set; }
    public int ResultOffsetY { get; private set; }
    public int ResultWidth { get; private set; }
    public int ResultHeight { get; private set; }

    public VisualPickerWindow(string exePath, string exeArgs,
        int initialX, int initialY, int initialW, int initialH)
    {
        InitializeComponent();
        _exePath = exePath;
        _exeArgs = exeArgs;
        ResultOffsetX = initialX;
        ResultOffsetY = initialY;
        ResultWidth = initialW;
        ResultHeight = initialH;

        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        TxtStatus.Text = "正在启动目标程序...";

        try
        {
            _process = Process.Start(new ProcessStartInfo
            {
                FileName = _exePath,
                Arguments = _exeArgs,
                UseShellExecute = true
            });

            if (_process == null)
            {
                TxtStatus.Text = "启动失败！";
                return;
            }

            _process.EnableRaisingEvents = true;
            _process.Exited += (_, _) => Dispatcher.Invoke(() =>
            {
                TxtStatus.Text = "目标程序已关闭";
                BtnConfirm.IsEnabled = false;
                _overlayRect?.Close();
            });

            // 开始轮询查找目标窗口
            _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _pollTimer.Tick += PollForWindow;
            _pollTimer.Start();
        }
        catch (Exception ex)
        {
            TxtStatus.Text = $"启动失败：{ex.Message}";
        }
    }

    private void PollForWindow(object? sender, EventArgs e)
    {
        if (_process == null || _process.HasExited)
        {
            _pollTimer?.Stop();
            return;
        }

        var hwnd = FindMainWindow((uint)_process.Id);
        if (hwnd == IntPtr.Zero) return;

        _pollTimer?.Stop();
        _targetHwnd = hwnd;
        TxtStatus.Text = "已找到目标窗口！请拖拽红色框到 Logo 位置";
        BtnConfirm.IsEnabled = true;

        // 获取目标窗口客户区的屏幕坐标
        var clientOrigin = new PickerNativeMethods.POINT { X = 0, Y = 0 };
        PickerNativeMethods.ClientToScreen(_targetHwnd, ref clientOrigin);

        // 在目标窗口上创建可拖拽的红色半透明矩形
        _overlayRect = new OverlayRectWindow(
            clientOrigin.X + ResultOffsetX,
            clientOrigin.Y + ResultOffsetY,
            ResultWidth,
            ResultHeight);

        _overlayRect.PositionChanged += OnOverlayPositionChanged;
        _overlayRect.Show();
    }

    private void OnOverlayPositionChanged()
    {
        if (_overlayRect == null || _targetHwnd == IntPtr.Zero) return;

        // 获取目标窗口客户区的屏幕坐标
        var clientOrigin = new PickerNativeMethods.POINT { X = 0, Y = 0 };
        PickerNativeMethods.ClientToScreen(_targetHwnd, ref clientOrigin);

        // 计算相对偏移
        ResultOffsetX = (int)_overlayRect.Left - clientOrigin.X;
        ResultOffsetY = (int)_overlayRect.Top - clientOrigin.Y;
        ResultWidth = (int)_overlayRect.Width;
        ResultHeight = (int)_overlayRect.Height;

        TxtCoords.Text = $"X={ResultOffsetX}, Y={ResultOffsetY}, W={ResultWidth}, H={ResultHeight}";
    }

    private IntPtr FindMainWindow(uint processId)
    {
        IntPtr found = IntPtr.Zero;

        PickerNativeMethods.EnumWindows((hwnd, _) =>
        {
            PickerNativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid != processId) return true;
            if (!PickerNativeMethods.IsWindowVisible(hwnd)) return true;

            int exStyle = PickerNativeMethods.GetWindowLong(hwnd, -20); // GWL_EXSTYLE
            if ((exStyle & 0x00000080) != 0) return true; // WS_EX_TOOLWINDOW

            int titleLen = PickerNativeMethods.GetWindowTextLength(hwnd);
            if (titleLen > 0)
            {
                found = hwnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        return found;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        OnOverlayPositionChanged(); // 确保最新坐标
        _overlayRect?.Close();
        KillTargetProcess();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _overlayRect?.Close();
        KillTargetProcess();
        DialogResult = false;
        Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _pollTimer?.Stop();
        _overlayRect?.Close();
        KillTargetProcess();
    }

    private void KillTargetProcess()
    {
        try
        {
            if (_process != null && !_process.HasExited)
                _process.Kill();
        }
        catch { }
        _process?.Dispose();
    }
}
