using System;
using System.Windows;
using System.Windows.Threading;

namespace AppWrapper.ConfigTool;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"程序发生错误：\n\n{e.Exception}", "AppWrapper 配置工具 - 错误",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"程序发生严重错误：\n\n{e.ExceptionObject}", "AppWrapper 配置工具 - 错误",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
