using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using EasyShot.Core;

namespace EasyShot.Overlay;

public partial class ToolbarWindow : Window
{
    private readonly OverlaySession _session;
    private readonly ToggleButton[] _toolButtons;
    private IntPtr _placedMonitor;
    private Point? _manualPosition;
    private Point _dragCursor;
    private Point _dragWindow;
    private Int32Rect _lastSelection;
    private MonitorInfo? _lastMonitor;
    private bool _stateReady;
    private AnnotationTool _stateTool;
    private bool _stateCanUndo;
    private bool _stateCanRedo;
    private bool _stateCanScroll;
    private IReadOnlyList<MonitorInfo>? _monitors;
    private bool _layoutValid;
    private IntPtr _layoutMonitor;
    private uint _layoutDpi;
    private int _layoutWorkX;
    private int _layoutWorkY;
    private int _layoutWorkWidth;
    private int _layoutWorkHeight;
    private Visibility _layoutScrollVisibility;
    private int _layoutWidth;
    private int _layoutHeight;

    internal ToolbarWindow(OverlaySession session)
    {
        _session = session;
        InitializeComponent();
        _toolButtons = new[]
        {
            SelectButton, RectangleButton, ArrowButton, PenButton, TextButton, NumberButton, MosaicButton
        };
        PreviewKeyDown += (_, e) => e.Handled = _session.HandleKey(e.Key, Keyboard.Modifiers);
        UpdateState();
    }

    internal void Place(Int32Rect selection, MonitorInfo monitor, double scale)
    {
        _lastSelection = selection;
        _lastMonitor = monitor;
        if (_manualPosition is { } position)
        {
            _monitors ??= ScreenInfo.GetMonitors();
            var point = new NativeMethods.Point { X = (int)position.X, Y = (int)position.Y };
            var handle = NativeMethods.MonitorFromPoint(point, NativeMethods.MonitorDefaultToNearest);
            monitor = _monitors.FirstOrDefault(m => m.Handle == handle) ?? monitor;
        }
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        var info = new NativeMethods.MonitorInfoEx { Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>() };
        var work = monitor.Bounds;
        if (NativeMethods.GetMonitorInfo(monitor.Handle, ref info))
            work = new Int32Rect(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top);

        if (_placedMonitor != monitor.Handle)
        {
            // 先移动至目标屏，让 WPF 接收该屏 DPI，再约束布局宽高。
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HwndTopmost, work.X, work.Y,
                Math.Min(work.Width, Math.Max(1, (int)Math.Ceiling(ActualWidth * scale))),
                Math.Min(work.Height, Math.Max(1, (int)Math.Ceiling(ActualHeight * scale))), NativeMethods.SwpNoActivate);
            _placedMonitor = monitor.Handle;
        }
        var dpi = NativeMethods.GetDpiForWindow(hwnd);
        if (dpi > 0) scale = dpi / 96.0;
        var height = 0;
        var scrollVisibility = StartScrollButton.Visibility;
        if (!_layoutValid || _layoutMonitor != monitor.Handle || _layoutDpi != dpi ||
            _layoutWorkX != work.X || _layoutWorkY != work.Y ||
            _layoutWorkWidth != work.Width || _layoutWorkHeight != work.Height ||
            _layoutScrollVisibility != scrollVisibility)
        {
            MaxWidth = work.Width / scale;
            MaxHeight = work.Height / scale;
            MinHeight = Math.Min(40, MaxHeight);
            var content = (FrameworkElement)Content;
            content.Measure(new Size(MaxWidth, MaxHeight));
            UpdateLayout();
            _layoutWidth = Math.Clamp((int)Math.Ceiling(content.DesiredSize.Width * scale), 1, work.Width);
            _layoutHeight = height = Math.Clamp((int)Math.Ceiling(Math.Max(MinHeight, content.DesiredSize.Height) * scale), 1, work.Height);
            _layoutMonitor = monitor.Handle;
            _layoutDpi = dpi;
            _layoutWorkX = work.X;
            _layoutWorkY = work.Y;
            _layoutWorkWidth = work.Width;
            _layoutWorkHeight = work.Height;
            _layoutScrollVisibility = scrollVisibility;
            _layoutValid = true;
        }
        else
        {
            height = _layoutHeight;
        }
        var width = _layoutWidth;
        var gap = (int)Math.Round(8 * scale);

        var x = selection.X;
        var y = selection.Y + selection.Height + gap;

        if (y + height > work.Y + work.Height)
        {
            y = selection.Y - height - gap;
        }

        if (y < work.Y)
        {
            y = selection.Y + gap;
        }

        if (_manualPosition is { } manual)
        {
            x = (int)Math.Round(manual.X);
            y = (int)Math.Round(manual.Y);
        }

        x = Math.Clamp(x, work.X, work.X + work.Width - width);
        y = Math.Clamp(y, work.Y, work.Y + work.Height - height);

        NativeMethods.SetWindowPos(hwnd, NativeMethods.HwndTopmost, x, y, width, height,
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);

        Opacity = 1;
        Show();
    }

    internal void EnsureAboveOverlay()
    {
        if (!IsVisible) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HwndTopmost, 0, 0, 0, 0,
            NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);
    }

    private void OnDragStarted(object sender, DragStartedEventArgs e)
    {
        NativeMethods.GetCursorPos(out var cursor);
        NativeMethods.GetWindowRect(new WindowInteropHelper(this).Handle, out var rect);
        _dragCursor = new Point(cursor.X, cursor.Y);
        _dragWindow = new Point(rect.Left, rect.Top);
    }

    private void OnDragDelta(object sender, DragDeltaEventArgs e)
    {
        NativeMethods.GetCursorPos(out var cursor);
        _manualPosition = _dragWindow + (new Point(cursor.X, cursor.Y) - _dragCursor);
        if (_lastMonitor is not null) Place(_lastSelection, _lastMonitor, 1);
    }

    internal void UpdateState()
    {
        var canScroll = _session.CanStartScrollCapture;
        if (_stateReady && _stateTool == _session.Tool && _stateCanUndo == _session.CanUndo &&
            _stateCanRedo == _session.CanRedo && _stateCanScroll == canScroll)
        {
            return;
        }

        _stateReady = true;
        _stateTool = _session.Tool;
        _stateCanUndo = _session.CanUndo;
        _stateCanRedo = _session.CanRedo;
        _stateCanScroll = canScroll;

        StartScrollButton.Visibility = canScroll ? Visibility.Visible : Visibility.Collapsed;
        UndoButton.IsEnabled = _session.CanUndo;
        RedoButton.IsEnabled = _session.CanRedo;
        SyncToolButtons();
    }

    private void OnToolClick(object sender, RoutedEventArgs e)
    {
        _session.SetTool(Enum.Parse<AnnotationTool>(((FrameworkElement)sender).Tag.ToString()!));
        SyncToolButtons();
    }

    private void SyncToolButtons()
    {
        var currentTool = _session.Tool.ToString();
        foreach (var button in _toolButtons)
        {
            button.IsChecked = button.Tag.ToString() == currentTool;
        }
    }

    private void OnColorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (((ComboBox)sender).SelectedItem is ComboBoxItem item)
        {
            _session.SetColor((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(item.Tag.ToString()!));
        }
    }

    private void OnThicknessChanged(object sender, SelectionChangedEventArgs e)
    {
        if (((ComboBox)sender).SelectedItem is ComboBoxItem item)
        {
            _session.SetThickness(double.Parse(item.Tag.ToString()!));
        }
    }

    private void OnTextSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (((ComboBox)sender).SelectedItem is ComboBoxItem item)
            _session.TextSize = double.Parse(item.Tag.ToString()!);
    }

    private void OnUndo(object sender, RoutedEventArgs e) => _session.Undo();
    private void OnRedo(object sender, RoutedEventArgs e) => _session.Redo();
    private void OnCopy(object sender, RoutedEventArgs e) => _session.Copy();
    private void OnSave(object sender, RoutedEventArgs e) => _session.Save();
    private void OnPin(object sender, RoutedEventArgs e) => _session.Pin();
    private void OnClose(object sender, RoutedEventArgs e) => _session.Cancel();
    private void OnStartScroll(object sender, RoutedEventArgs e) => _session.BeginScrollCapture();
    private void OnOcr(object sender, RoutedEventArgs e) => _session.RecognizeText();
    private void OnQr(object sender, RoutedEventArgs e) => _session.RecognizeCodes();

    internal UIElement TakeContent()
    {
        DragGrip.Visibility = Visibility.Collapsed;
        var content = (UIElement)Content;
        Content = null;
        return content;
    }
}
