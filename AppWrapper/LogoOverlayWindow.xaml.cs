using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AppWrapper.Models;
using AppWrapper.Native;

namespace AppWrapper;

public partial class LogoOverlayWindow : Window
{
    private readonly LogoOverlayConfig _config;
    private IntPtr _hwnd;

    public LogoOverlayWindow(LogoOverlayConfig config)
    {
        InitializeComponent();
        _config = config;

        // 初始大小随便给，后面用 SetWindowPos 精确控制
        Width = 1;
        Height = 1;
        Left = -9999;
        Top = -9999;

        LoadLogoImage();
        SetBackgroundColor();

        Loaded += OnLoaded;
    }

    private void LoadLogoImage()
    {
        var imagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _config.ImagePath);
        if (File.Exists(imagePath))
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            LogoImage.Source = bitmap;
        }
    }

    private void SetBackgroundColor()
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(_config.BackgroundColor);
            OverlayGrid.Background = new SolidColorBrush(color);
        }
        catch
        {
            OverlayGrid.Background = Brushes.White;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = NativeMethods.GetWindowLong(_hwnd, NativeMethods.GWL_EXSTYLE);
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW;
        exStyle |= NativeMethods.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLong(_hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
    }

    /// <summary>
    /// 用 Win32 API 直接设置窗口位置和大小（物理像素，绕过 WPF DPI 转换）
    /// </summary>
    public void SetPositionAndSize(int x, int y, int width, int height)
    {
        if (_hwnd == IntPtr.Zero)
            _hwnd = new WindowInteropHelper(this).Handle;

        if (_hwnd == IntPtr.Zero) return;

        NativeMethods.SetWindowPos(
            _hwnd,
            NativeMethods.HWND_TOPMOST,
            x, y, width, height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    public void EnsureTopmost()
    {
        if (_hwnd == IntPtr.Zero) return;

        NativeMethods.SetWindowPos(
            _hwnd,
            NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }
}
