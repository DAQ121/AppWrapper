using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using AppWrapper.ConfigTool.Models;
using Microsoft.Win32;

namespace AppWrapper.ConfigTool;

public partial class MainWindow : Window
{
    private readonly string _configToolDir;
    private string _appWrapperDir;
    private string _configPath;
    private readonly ObservableCollection<LogoOverlayConfig> _logos = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public MainWindow()
    {
        InitializeComponent();

        _configToolDir = AppDomain.CurrentDomain.BaseDirectory;
        _appWrapperDir = FindAppWrapperDir();
        _configPath = Path.Combine(_appWrapperDir, "config.json");

        LogoList.ItemsSource = _logos;
        LoadConfig();
    }

    private string FindAppWrapperDir()
    {
        if (File.Exists(Path.Combine(_configToolDir, "AppWrapper.exe")))
            return _configToolDir;

        try
        {
            var current = new DirectoryInfo(_configToolDir);
            while (current != null)
            {
                if (File.Exists(Path.Combine(current.FullName, "AppWrapper.sln")))
                {
                    var candidates = Directory.GetFiles(
                        Path.Combine(current.FullName, "AppWrapper"),
                        "AppWrapper.exe", SearchOption.AllDirectories);
                    foreach (var candidate in candidates)
                    {
                        if (!candidate.Contains("ConfigTool"))
                            return Path.GetDirectoryName(candidate)!;
                    }
                    break;
                }
                current = current.Parent;
            }
        }
        catch { }

        return _configToolDir;
    }

    private void LoadConfig()
    {
        if (!File.Exists(_configPath)) return;

        try
        {
            var json = File.ReadAllText(_configPath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, _jsonOptions);
            if (config == null) return;

            TxtTargetExe.Text = config.TargetExePath;
            TxtTargetArgs.Text = config.TargetExeArgs;
            TxtSplashImage.Text = config.Splash.ImagePath;
            TxtSplashDuration.Text = config.Splash.DurationSeconds.ToString(CultureInfo.InvariantCulture);
            TxtSplashFadeOut.Text = config.Splash.FadeOutSeconds.ToString(CultureInfo.InvariantCulture);

            _logos.Clear();
            foreach (var logo in config.LogoOverlays)
                _logos.Add(logo);

            PreviewImage(TxtSplashImage.Text, ImgSplashPreview);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载配置文件失败：\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private AppConfig BuildConfig()
    {
        return new AppConfig
        {
            TargetExePath = TxtTargetExe.Text.Trim(),
            TargetExeArgs = TxtTargetArgs.Text.Trim(),
            Splash = new SplashConfig
            {
                ImagePath = TxtSplashImage.Text.Trim(),
                DurationSeconds = double.TryParse(TxtSplashDuration.Text, out var d) ? d : 3.0,
                FadeOutSeconds = double.TryParse(TxtSplashFadeOut.Text, out var f) ? f : 0.5
            },
            LogoOverlays = _logos.ToList()
        };
    }

    private bool SaveConfig()
    {
        try
        {
            var config = BuildConfig();
            var json = JsonSerializer.Serialize(config, _jsonOptions);
            File.WriteAllText(_configPath, json);

            var assetsDir = Path.Combine(_appWrapperDir, "Assets");
            if (!Directory.Exists(assetsDir))
                Directory.CreateDirectory(assetsDir);

            CopyImageToAssets(config.Splash.ImagePath, assetsDir, "splash",
                path => TxtSplashImage.Text = path);

            for (int i = 0; i < _logos.Count; i++)
            {
                var idx = i;
                CopyImageToAssets(_logos[i].ImagePath, assetsDir, $"logo{(i == 0 ? "" : (i + 1).ToString())}",
                    path => _logos[idx].ImagePath = path);
            }

            // 重新保存（路径可能已更新为相对路径）
            config = BuildConfig();
            json = JsonSerializer.Serialize(config, _jsonOptions);
            File.WriteAllText(_configPath, json);

            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"保存配置失败：\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void CopyImageToAssets(string imagePath, string assetsDir, string prefix, Action<string> updatePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath)) return;
        if (!Path.IsPathRooted(imagePath) || !File.Exists(imagePath)) return;

        var ext = Path.GetExtension(imagePath);
        var destName = $"{prefix}{ext}";
        var destPath = Path.Combine(assetsDir, destName);

        if (!string.Equals(Path.GetFullPath(imagePath), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
            File.Copy(imagePath, destPath, true);

        updatePath($"Assets/{destName}");
    }

    // --- Logo 列表操作 ---

    private void AddLogo_Click(object sender, RoutedEventArgs e)
    {
        _logos.Add(new LogoOverlayConfig());
    }

    private void RemoveLogo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is LogoOverlayConfig item)
            _logos.Remove(item);
    }

    private void BrowseLogoItemImage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is LogoOverlayConfig item)
        {
            var path = BrowseImage("选择 Logo 遮盖图片");
            if (path != null)
                item.ImagePath = path;
        }
    }

    // --- 浏览按钮 ---

    private void BrowseTargetExe_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择目标 EXE 程序",
            Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
            TxtTargetExe.Text = dlg.FileName;
    }

    private void BrowseSplashImage_Click(object sender, RoutedEventArgs e)
    {
        var path = BrowseImage("选择启动画面图片");
        if (path != null)
        {
            TxtSplashImage.Text = path;
            PreviewImage(path, ImgSplashPreview);
        }
    }

    private string? BrowseImage(string title)
    {
        var dlg = new OpenFileDialog
        {
            Title = title,
            Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件 (*.*)|*.*"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    private void PreviewImage(string path, System.Windows.Controls.Image imageControl)
    {
        try
        {
            var fullPath = Path.IsPathRooted(path) ? path : Path.Combine(_appWrapperDir, path);
            if (!File.Exists(fullPath)) return;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            imageControl.Source = bitmap;
        }
        catch { }
    }

    // --- 保存按钮 ---

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (SaveConfig())
            MessageBox.Show($"配置已保存！\n\n保存位置：{_configPath}", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void SaveAndLaunch_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveConfig()) return;

        var wrapperPath = Path.Combine(_appWrapperDir, "AppWrapper.exe");
        if (!File.Exists(wrapperPath))
        {
            MessageBox.Show(
                $"未找到 AppWrapper.exe\n\n已搜索目录：{_appWrapperDir}\n\n请确保已编译 AppWrapper 项目。",
                "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = wrapperPath,
            WorkingDirectory = _appWrapperDir,
            UseShellExecute = true
        });
        Close();
    }
}