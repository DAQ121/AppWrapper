using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace AppWrapper.ConfigTool;

/// <summary>
/// 可拖拽、可调整大小的红色半透明矩形覆盖窗口，用于可视化定位。
/// </summary>
public partial class OverlayRectWindow : Window
{
    private bool _isDragging;
    private Point _dragStart;

    public event Action? PositionChanged;

    public OverlayRectWindow(double left, double top, double width, double height)
    {
        InitializeComponent();

        Left = left;
        Top = top;
        Width = Math.Max(width, 20);
        Height = Math.Max(height, 20);

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseMove += OnMouseMove;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // 如果不是在 ResizeThumb 上按下，则开始拖拽移动
        if (e.OriginalSource is not System.Windows.Shapes.Path)
        {
            _isDragging = true;
            _dragStart = e.GetPosition(this);
            CaptureMouse();
        }
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            PositionChanged?.Invoke();
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;

        var screenPos = e.GetPosition(this);
        Left += screenPos.X - _dragStart.X;
        Top += screenPos.Y - _dragStart.Y;
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        Width = Math.Max(20, Width + e.HorizontalChange);
        Height = Math.Max(20, Height + e.VerticalChange);
        PositionChanged?.Invoke();
    }
}
