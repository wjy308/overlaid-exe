using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Overlaid.App.Interop;
using Overlaid.Core.Models;

namespace Overlaid.App.Views;

public partial class RegionSelectionWindow : Window
{
    private NativePoint _start;
    private bool _dragging;

    public RegionSelectionWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
    }

    public PixelRect? SelectedBounds { get; private set; }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        _ = NativeMethods.SetWindowPos(
            handle,
            NativeMethods.HwndTopMost,
            NativeMethods.GetSystemMetrics(NativeMethods.SmXVirtualScreen),
            NativeMethods.GetSystemMetrics(NativeMethods.SmYVirtualScreen),
            NativeMethods.GetSystemMetrics(NativeMethods.SmCxVirtualScreen),
            NativeMethods.GetSystemMetrics(NativeMethods.SmCyVirtualScreen),
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!NativeMethods.GetCursorPos(out _start))
        {
            return;
        }

        _dragging = true;
        SelectionBorder.Visibility = Visibility.Visible;
        Mouse.Capture(this);
        UpdateSelection(_start);
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || !NativeMethods.GetCursorPos(out var current))
        {
            return;
        }

        UpdateSelection(current);
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging || !NativeMethods.GetCursorPos(out var end))
        {
            CancelSelection();
            return;
        }

        _dragging = false;
        Mouse.Capture(null);

        var left = Math.Min(_start.X, end.X);
        var top = Math.Min(_start.Y, end.Y);
        var width = Math.Abs(end.X - _start.X);
        var height = Math.Abs(end.Y - _start.Y);

        if (width < 8 || height < 8)
        {
            SelectionBorder.Visibility = Visibility.Collapsed;
            return;
        }

        SelectedBounds = new PixelRect(left, top, width, height);
        DialogResult = true;
        e.Handled = true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CancelSelection();
            e.Handled = true;
        }
    }

    private void UpdateSelection(NativePoint current)
    {
        var startPoint = PointFromScreen(new Point(_start.X, _start.Y));
        var currentPoint = PointFromScreen(new Point(current.X, current.Y));
        var left = Math.Min(startPoint.X, currentPoint.X);
        var top = Math.Min(startPoint.Y, currentPoint.Y);
        var width = Math.Abs(currentPoint.X - startPoint.X);
        var height = Math.Abs(currentPoint.Y - startPoint.Y);

        Canvas.SetLeft(SelectionBorder, left);
        Canvas.SetTop(SelectionBorder, top);
        SelectionBorder.Width = width;
        SelectionBorder.Height = height;
        SizeText.Text = $"{Math.Abs(current.X - _start.X)} × {Math.Abs(current.Y - _start.Y)} px";
    }

    private void CancelSelection()
    {
        _dragging = false;
        Mouse.Capture(null);
        DialogResult = false;
    }
}
