# AppWrapper

Windows EXE 套壳应用。在不修改原始 EXE 的前提下，覆盖其启动画面和窗口内 Logo。

## 技术栈

- .NET 8, WPF (C#)
- Win32 P/Invoke (`SetWindowPos`, `SetWinEventHook`, `ClientToScreen`, `EnumWindows`)
- 目标平台：Windows x64

## 项目结构

```
AppWrapper.sln
├── AppWrapper/                    # 主程序（套壳启动器）
│   ├── App.xaml.cs                # 应用入口，启动流程调度
│   ├── SplashWindow.xaml/.cs      # 启动画面（覆盖原始启动界面，定时淡出）
│   ├── LogoOverlayWindow.xaml/.cs # Logo 遮盖层（透明置顶窗口，用 SetWindowPos 定位）
│   ├── Services/
│   │   ├── WindowTracker.cs       # 核心：WinEventHook + 定时器跟踪目标窗口位置
│   │   ├── ProcessLauncher.cs     # 启动/管理目标 EXE 进程
│   │   └── ConfigService.cs       # 读取 config.json
│   ├── Native/NativeMethods.cs    # Win32 API P/Invoke 声明
│   ├── Models/AppConfig.cs        # 配置数据模型
│   ├── Assets/                    # splash.png, logo.png
│   └── config.json                # 运行时配置
│
├── AppWrapper.ConfigTool/         # 配置工具（GUI）
│   ├── MainWindow.xaml/.cs        # 配置表单（文件选择、参数输入、图片预览）
│   ├── VisualPickerWindow.xaml/.cs # 可视化定位控制窗口
│   ├── OverlayRectWindow.xaml/.cs  # 可拖拽红色矩形（定位用）
│   ├── Models/AppConfig.cs        # 配置模型（独立副本，不引用主项目）
│   └── Native/PickerNativeMethods.cs
│
└── nuget.config                   # 清空远程源，支持离线编译
```

## 构建

```bash
# 离线编译（无需联网）
dotnet build -c Release

# 发布独立 EXE（需联网下载运行时包）
dotnet publish AppWrapper -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## 配置 (config.json)

```json
{
  "targetExePath": "C:\\path\\to\\target.exe",
  "targetExeArgs": "",
  "splash": { "imagePath": "Assets/splash.png", "durationSeconds": 3, "fadeOutSeconds": 0.5 },
  "logoOverlay": { "imagePath": "Assets/logo.png", "offsetX": 0, "offsetY": 0, "width": 150, "height": 50, "backgroundColor": "#FFFFFF" }
}
```

## 核心机制

- Logo 覆盖层使用 `SetWindowPos` 直接操作物理像素坐标（绕过 WPF DPI 转换）
- `WindowTracker` 通过 `SetWinEventHook` 监听 `EVENT_OBJECT_LOCATIONCHANGE` + 50ms 定时器双重保障位置同步
- 目标窗口销毁时不退出，而是重新查找同进程的新窗口（应对目标程序有自己启动画面的情况）
- 仅在目标进程退出时才关闭 AppWrapper

## 注意事项

- 开发环境是 macOS，WPF 只能在 Windows 上编译运行
- ConfigTool 和 AppWrapper 是独立项目，ConfigTool 不引用 AppWrapper（避免 WinExe 引用冲突）
- ConfigTool 会自动查找 AppWrapper.exe 的编译输出目录（通过向上搜索 AppWrapper.sln）
- 目标程序若需管理员权限，AppWrapper 也需要（修改 app.manifest 中 `asInvoker` → `requireAdministrator`）
- 某些 DirectX/GPU 渲染的程序可能覆盖 Topmost 窗口
