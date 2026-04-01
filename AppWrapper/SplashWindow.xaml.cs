using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using AppWrapper.Models;
using AppWrapper.Native;

namespace AppWrapper;

public partial class SplashWindow : Window
{
    private readonly SplashConfig _config;

    public SplashWindow(SplashConfig config)
    {
        InitializeComponent();
        _config = config;
        LoadSplashImage();
    }

    private void LoadSplashImage()
    {
        var imagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _config.ImagePath);
        if (File.Exists(imagePath))
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            SplashImage.Source = bitmap;

            // 按图片原始尺寸设定窗口大小，但不超过屏幕的 70%
            var workArea = SystemParameters.WorkArea;
            double maxW = workArea.Width * 0.7;
            double maxH = workArea.Height * 0.7;
            double imgW = bitmap.PixelWidth;
            double imgH = bitmap.PixelHeight;

            if (imgW > maxW || imgH > maxH)
            {
                double scale = Math.Min(maxW / imgW, maxH / imgH);
                imgW *= scale;
                imgH *= scale;
            }

            Width = imgW;
            Height = imgH;
        }
        else
        {
            Width = 600;
            Height = 400;
            Background = Brushes.Black;
        }
    }

    public void StartFadeOut(Action? onCompleted = null)
    {
        var fadeOut = new DoubleAnimation
        {
            From = 1.0,
            To = 0.0,
            Duration = TimeSpan.FromSeconds(_config.FadeOutSeconds),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        fadeOut.Completed += (_, _) =>
        {
            Close();
            onCompleted?.Invoke();
        };

        BeginAnimation(OpacityProperty, fadeOut);
    }

    /// <summary>
    /// 用 Win32 强制拉到最顶层（在 overlay 之上）
    /// </summary>
    public void EnsureTopmost()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }
}
