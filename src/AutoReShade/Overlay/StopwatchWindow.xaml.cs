using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AutoReShade.Core.Duel;
using AutoReShade.Core.Settings;
using AutoReShade.Native;

namespace AutoReShade.Overlay;

/// <summary>The 1v1 stopwatch: a small transparent, always-on-top, click-through window above the game.</summary>
public partial class StopwatchWindow : Window
{
    private const double SmallTextRatio = 0.32;
    private const double MinSize = 0.02;
    private const double MaxSize = 0.2;
    private const double SizeStep = 0.005;
    private static readonly Brush RunningBrush = Brushes.White;
    private static readonly Brush StoppedBrush = new SolidColorBrush(Color.FromRgb(0xB8, 0xB0, 0xAA));

    private readonly DispatcherTimer _topmostTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private IntPtr _hwnd;
    private bool _dragging;

    public StopwatchWindow()
    {
        InitializeComponent();
        _topmostTimer.Tick += (_, _) => OverlayWindowStyle.KeepOnTop(_hwnd);
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseWheel += OnMouseWheel;
        KeyDown += (_, e) =>
        {
            if (IsAdjusting && e.Key is Key.Enter or Key.Escape) EndAdjust();
        };
    }

    /// <summary>Raised while the player moves or resizes the stopwatch: centre X, top Y and size as fractions of the monitor.</summary>
    public event Action<double, double, double>? Adjusted;

    public event Action? AdjustFinished;

    public bool IsAdjusting { get; private set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        OverlayWindowStyle.SetClickThrough(_hwnd, !IsAdjusting);
    }

    public void BeginAdjust()
    {
        IsAdjusting = true;
        OverlayWindowStyle.SetClickThrough(_hwnd, false);
    }

    public void EndAdjust()
    {
        if (!IsAdjusting) return;
        IsAdjusting = false;
        OverlayWindowStyle.SetClickThrough(_hwnd, true);
        AdjustFinished?.Invoke();
    }

    /// <summary>Shows the current time where the settings say, or hides the window when it should not be seen.</summary>
    public void Refresh(DuelStopwatch watch, StopwatchSettings settings, Win32.RECT monitor, bool isAllowedOnScreen)
    {
        var visible = IsAdjusting || (settings.Enabled && watch.IsUsed && isAllowedOnScreen);
        if (!visible || monitor.Height <= 0)
        {
            if (IsVisible) Hide();
            _topmostTimer.Stop();
            return;
        }

        ShowTexts(watch);
        SetTextSizes(settings.Size * monitor.Height);
        if (!IsVisible)
        {
            Show();
            _topmostTimer.Start();
            OverlayWindowStyle.KeepOnTop(_hwnd);
            if (IsAdjusting) Activate();
        }
        if (!_dragging) Place(settings, monitor);
    }

    private void ShowTexts(DuelStopwatch watch)
    {
        TimeText.Text = DuelFormatter.FormatTime(watch.Elapsed);
        TimeText.Foreground = watch.IsRunning ? RunningBrush : StoppedBrush;
        RoundsText.Text = DuelFormatter.RoundsLine(watch.Rounds);
        RoundsText.Visibility = watch.Rounds.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var comparison = DuelFormatter.Comparison(watch.Rounds, watch.Elapsed);
        ComparisonText.Text = comparison ?? string.Empty;
        ComparisonText.Visibility = comparison is null ? Visibility.Collapsed : Visibility.Visible;
        AdjustHint.Visibility = IsAdjusting ? Visibility.Visible : Visibility.Collapsed;
        Frame.BorderThickness = new Thickness(IsAdjusting ? 3 : 1);
    }

    private void SetTextSizes(double digitsHeightPixels)
    {
        var dpiScaleY = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var big = Math.Max(12, digitsHeightPixels / dpiScaleY);
        TimeText.FontSize = big;
        RoundsText.FontSize = Math.Max(11, big * SmallTextRatio);
        ComparisonText.FontSize = Math.Max(11, big * SmallTextRatio);
    }

    private void Place(StopwatchSettings settings, Win32.RECT monitor)
    {
        if (_hwnd == IntPtr.Zero) return;
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        var width = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        var left = monitor.Left + (int)Math.Round(Math.Clamp(settings.X, 0, 1) * monitor.Width) - width / 2;
        var top = monitor.Top + (int)Math.Round(Math.Clamp(settings.Y, 0, 1) * monitor.Height);
        left = Math.Clamp(left, monitor.Left, Math.Max(monitor.Left, monitor.Right - width));
        top = Math.Clamp(top, monitor.Top, Math.Max(monitor.Top, monitor.Bottom - height));
        if (Win32.GetWindowRect(_hwnd, out var actual) && actual.Left == left && actual.Top == top) return;
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, left, top, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsAdjusting) return;
        _dragging = true;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            return;
        }
        finally
        {
            _dragging = false;
        }
        ReportPosition(null);
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!IsAdjusting) return;
        var monitor = Win32.MonitorBounds(Win32.MonitorFromWindow(_hwnd, Win32.MONITOR_DEFAULTTONEAREST));
        if (monitor.Height <= 0) return;
        var current = TimeText.FontSize * VisualTreeHelper.GetDpi(this).DpiScaleY / monitor.Height;
        ReportPosition(Math.Clamp(current + (e.Delta > 0 ? SizeStep : -SizeStep), MinSize, MaxSize));
    }

    private void ReportPosition(double? newSize)
    {
        if (!Win32.GetWindowRect(_hwnd, out var rect)) return;
        var monitor = Win32.MonitorBounds(Win32.MonitorFromWindow(_hwnd, Win32.MONITOR_DEFAULTTONEAREST));
        if (monitor.Width <= 0 || monitor.Height <= 0) return;
        var centreX = (rect.Left + rect.Width / 2.0 - monitor.Left) / monitor.Width;
        var top = (rect.Top - monitor.Top) / (double)monitor.Height;
        var size = newSize ?? TimeText.FontSize * VisualTreeHelper.GetDpi(this).DpiScaleY / monitor.Height;
        Adjusted?.Invoke(Math.Clamp(centreX, 0, 1), Math.Clamp(top, 0, 0.98), size);
    }
}
