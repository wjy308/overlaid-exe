using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Overlaid.App.Interop;
using Overlaid.Core.Models;

namespace Overlaid.App.Views;

public partial class OverlayWindow : Window
{
    private const int MaximumQueuedAlerts = 8;
    private readonly ConcurrentQueue<(MechanicAlert Alert, int Duration)> _queue = new();
    private bool _processing;
    private bool _closing;

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
    }

    public void Enqueue(MechanicAlert alert, int durationMilliseconds)
    {
        while (_queue.Count >= MaximumQueuedAlerts && _queue.TryDequeue(out _))
        {
        }

        _queue.Enqueue((alert, Math.Clamp(durationMilliseconds, 750, 15_000)));
        _ = Dispatcher.InvokeAsync(ProcessQueueAsync);
    }

    public void CloseOverlay()
    {
        _closing = true;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_closing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        style |= NativeMethods.WsExTransparent |
                 NativeMethods.WsExToolWindow |
                 NativeMethods.WsExNoActivate;
        _ = NativeMethods.SetWindowLongPtr(handle, NativeMethods.GwlExStyle, new nint(style));
        _ = NativeMethods.SetWindowDisplayAffinity(handle, NativeMethods.WdaExcludeFromCapture);
    }

    private async Task ProcessQueueAsync()
    {
        if (_processing)
        {
            return;
        }

        _processing = true;
        try
        {
            while (_queue.TryDequeue(out var item))
            {
                Render(item.Alert);
                Opacity = 0;
                Show();

                BeginAnimation(
                    OpacityProperty,
                    new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));

                await Task.Delay(item.Duration);

                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220));
                BeginAnimation(OpacityProperty, fade);
                await Task.Delay(240);
                Hide();
            }
        }
        finally
        {
            _processing = false;
        }
    }

    private void Render(MechanicAlert alert)
    {
        RuleNameText.Text = alert.RuleName;
        MessageText.Text = alert.Message;
        ReadingText.Text = $"OCR: {alert.Reading.RawText}  ·  인식값 {alert.Reading.Value.ToString(CultureInfo.InvariantCulture)}";

        try
        {
            var color = (Color)ColorConverter.ConvertFromString(alert.AccentColor);
            AlertBorder.BorderBrush = new SolidColorBrush(color);
        }
        catch (FormatException)
        {
            AlertBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 122, 69));
        }
    }
}
