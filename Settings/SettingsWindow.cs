using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.IO;
using Microsoft.Win32;
using EasyShot.Config;
using EasyShot.Core;
using EasyShot.UI;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace EasyShot.Settings;

internal sealed class SettingsWindow : Window
{
    private readonly Func<AppConfig, string?> _apply;
    private readonly Dictionary<string, TextBox> _keys = new();
    private readonly TextBox _directory;
    private readonly CheckBox _autostart;
    private readonly CheckBox _copy;
    private readonly ComboBox _borderColor;
    private readonly ComboBox _pinColor;
    private readonly TextBox _pinColorHex;
    private readonly Border _borderPreview;
    private readonly Border _pinPreview;

    public SettingsWindow(AppConfig config, Func<AppConfig, string?> apply)
    {
        _apply = apply;
        Title = "EasyShot 设置";
        Width = 620;
        Height = Math.Min(800, SystemParameters.WorkArea.Height - 24);
        MinWidth = 500;
        MinHeight = 500;
        Background = (Brush)FindResource("ShotBackground");
        Foreground = (Brush)FindResource("ShotText");
        FontFamily = (FontFamily)FindResource("ShotFont");
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Resources.Add(typeof(ScrollBar), FindResource("ShotScrollBar"));
        Resources.Add(typeof(ToolTip), FindResource("ShotToolTip"));
        WindowAppearance.UseLightGreenTitleBar(this);

        var layout = new DockPanel { Margin = new Thickness(20, 16, 20, 16) };
        var footerPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        footerPanel.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("ShotBorder"), Margin = new Thickness(0, 0, 0, 8) });
        var footer = new Grid();
        var note = new TextBlock { Text = "更改将在保存后生效", Foreground = (Brush)FindResource("ShotMuted"), VerticalAlignment = VerticalAlignment.Center };
        footer.Children.Add(note);
        var save = new Button
        {
            Content = "保存设置", Style = (Style)FindResource("ShotPrimaryButton"),
            HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 118
        };
        save.Click += Save;
        footer.Children.Add(save);
        footerPanel.Children.Add(footer);
        DockPanel.SetDock(footerPanel, Dock.Bottom);
        layout.Children.Add(footerPanel);
        var panel = new StackPanel();
        layout.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 6, 0) });
        Content = layout;

        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(WindowAppearance.CreateIconBadge("Settings", 30, 17));
        var heading = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        heading.Children.Add(new TextBlock { Text = "偏好设置", FontSize = 21, FontWeight = FontWeights.SemiBold });
        heading.Children.Add(new TextBlock { Text = "EasyShot · 让截图更顺手", Foreground = (Brush)FindResource("ShotMuted"), Margin = new Thickness(0, 1, 0, 0), FontSize = 12 });
        header.Children.Add(heading);
        panel.Children.Add(header);

        var shortcuts = Section(panel, "Region", "快捷键", "点击输入框后按组合键；清空即不绑定。");
        foreach (var (key, label) in new[] { ("region", "区域截图（含窗口）"), ("fullscreen", "全屏截图") })
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var rowLabel = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(rowLabel);
            var box = new TextBox
            {
                Style = (Style)FindResource("ShotTextBox"), Padding = new Thickness(9, 5, 9, 5),
                Text = config.Hotkeys.GetValueOrDefault(key) ?? "", IsReadOnly = true,
                FontFamily = new FontFamily("Consolas"), ToolTip = "按组合键设置，Backspace 清除"
            };
            var placeholder = new TextBlock
            {
                Text = "未绑定 · 点击后按组合键", Foreground = (Brush)FindResource("ShotMuted"), FontSize = 12,
                Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false, Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed
            };
            box.TextChanged += (_, _) => placeholder.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed;
            var boxHost = new Grid();
            boxHost.Children.Add(box);
            boxHost.Children.Add(placeholder);
            Grid.SetColumn(boxHost, 1);
            row.Children.Add(boxHost);
            var clear = new Button
            {
                Content = ShotIconExtension.Create("Close", (Brush)FindResource("ShotMuted")), Style = (Style)FindResource("ShotButton"),
                Foreground = (Brush)FindResource("ShotMuted"), ToolTip = "清除快捷键", Margin = new Thickness(7, 0, 0, 0),
                Padding = new Thickness(8), Width = 34, Height = 30, HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            clear.Click += (_, _) => box.Text = "";
            Grid.SetColumn(clear, 2);
            row.Children.Add(clear);
            box.PreviewKeyDown += CaptureKey;
            shortcuts.Children.Add(row);
            _keys[key] = box;
        }

        var appearance = Section(panel, "Rectangle", "截图外观", "框线颜色独立于标注颜色，用于选区、窗口高亮和长截图。");
        var colorRow = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
        colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        colorRow.Children.Add(new TextBlock { Text = "截图框线颜色", VerticalAlignment = VerticalAlignment.Center });
        _borderPreview = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = (Brush)FindResource("ShotBorder"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(_borderPreview, 1);
        colorRow.Children.Add(_borderPreview);
        _borderColor = new ComboBox { Style = (Style)FindResource("ShotCombo"), MinWidth = 180, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (label, color) in new[] { ("珊瑚红", "#FF3B30"), ("天空蓝", "#007AFF"), ("薄荷绿", "#34C759"),
                     ("琥珀橙", "#FF9500"), ("明黄色", "#FFCC00"), ("紫罗兰", "#AF7AFF"), ("纯白", "#FFFFFF") })
            AddBorderColor(label, color);
        var selected = _borderColor.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
            TryParseColor(item.Tag.ToString(), out var parsed) && parsed == config.GetSelectionBorderColor());
        if (selected is null)
        {
            AddBorderColor("当前颜色", config.GetSelectionBorderColor().ToString());
            selected = (ComboBoxItem)_borderColor.Items[^1];
        }
        _borderColor.SelectedItem = selected;
        _borderColor.SelectionChanged += (_, _) => UpdateBorderPreview();
        Grid.SetColumn(_borderColor, 2);
        colorRow.Children.Add(_borderColor);
        UpdateBorderPreview();
        appearance.Children.Add(colorRow);

        var pin = Section(panel, "Pin", "贴图外观", "贴图线框独立配色，无缩放手柄；可选择预设色或输入 #RRGGBB。");
        var pinRow = new Grid();
        pinRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
        pinRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pinRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pinRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pinRow.Children.Add(new TextBlock { Text = "贴图框线颜色", VerticalAlignment = VerticalAlignment.Center });
        _pinPreview = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = (Brush)FindResource("ShotBorder"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(_pinPreview, 1);
        pinRow.Children.Add(_pinPreview);
        _pinColor = new ComboBox { Style = (Style)FindResource("ShotCombo"), Width = 130, Margin = new Thickness(0, 0, 8, 0) };
        _pinColorHex = new TextBox
        {
            Style = (Style)FindResource("ShotTextBox"), Text = "#" + config.GetPinBorderColor().ToString()[3..],
            FontFamily = new FontFamily("Consolas"), MinWidth = 105, MaxLength = 7, ToolTip = "十六进制 RGB 颜色，例如 #007AFF"
        };
        _pinColorHex.TextChanged += (_, _) => UpdatePinPreview();
        foreach (var (label, color) in new[] { ("天空蓝", "#007AFF"), ("珊瑚红", "#FF3B30"), ("薄荷绿", "#34C759"),
                     ("琥珀橙", "#FF9500"), ("明黄色", "#FFCC00"), ("紫罗兰", "#AF7AFF"), ("纯白", "#FFFFFF") })
        {
            var sample = new StackPanel { Orientation = Orientation.Horizontal };
            sample.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = (Brush)new BrushConverter().ConvertFromString(color)!, Stroke = new SolidColorBrush(Color.FromArgb(0x40, 0, 0, 0)), StrokeThickness = 0.8, Margin = new Thickness(0, 0, 8, 0) });
            sample.Children.Add(new TextBlock { Text = label });
            _pinColor.Items.Add(new ComboBoxItem { Content = sample, Tag = color });
        }
        _pinColor.SelectedItem = _pinColor.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
            string.Equals(item.Tag.ToString(), _pinColorHex.Text, StringComparison.OrdinalIgnoreCase));
        _pinColor.SelectionChanged += (_, _) =>
        {
            if (_pinColor.SelectedItem is ComboBoxItem item) _pinColorHex.Text = item.Tag.ToString()!;
        };
        Grid.SetColumn(_pinColor, 2);
        pinRow.Children.Add(_pinColor);
        Grid.SetColumn(_pinColorHex, 3);
        pinRow.Children.Add(_pinColorHex);
        pin.Children.Add(pinRow);
        UpdatePinPreview();

        var output = Section(panel, "Save", "保存与启动", "截图保持本地处理，偏好设置随程序保存。");
        output.Children.Add(new TextBlock { Text = "保存对话框初始目录", Foreground = (Brush)FindResource("ShotMuted"), Margin = new Thickness(0, 0, 0, 6) });
        var directoryRow = new Grid();
        directoryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        directoryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _directory = new TextBox { Text = config.SaveDirectory, Style = (Style)FindResource("ShotTextBox") };
        directoryRow.Children.Add(_directory);
        var browse = new Button { Content = ShotIconExtension.Create("Folder"), Style = (Style)FindResource("ShotButton"), ToolTip = "选择目录", Margin = new Thickness(7, 0, 0, 0), Padding = new Thickness(9), Width = 38 };
        Grid.SetColumn(browse, 1);
        directoryRow.Children.Add(browse);
        output.Children.Add(directoryRow);
        browse.Click += (_, _) =>
        {
            var dialog = new OpenFolderDialog { Title = "选择保存对话框的初始目录" };
            if (Directory.Exists(_directory.Text)) dialog.InitialDirectory = _directory.Text;
            if (dialog.ShowDialog(this) == true) _directory.Text = dialog.FolderName;
        };
        _autostart = new CheckBox { Style = (Style)FindResource("ShotSwitch"), Content = "登录 Windows 后启动 EasyShot", IsChecked = config.AutoStart, Margin = new Thickness(0, 10, 0, 0) };
        _copy = new CheckBox { Style = (Style)FindResource("ShotSwitch"), Content = "保存截图时同时复制到剪贴板", IsChecked = config.CopyOnSave, Margin = new Thickness(0, 8, 0, 2) };
        output.Children.Add(_autostart);
        output.Children.Add(_copy);
    }

    private static bool TryParseColor(string? text, out Color color)
    {
        color = default;
        var value = text?.Trim();
        if (value is not { Length: 7 } || value[0] != '#' ||
            !uint.TryParse(value[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)) return false;
        color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    private void UpdateBorderPreview()
    {
        if (_borderColor.SelectedItem is ComboBoxItem item && TryParseColor(item.Tag.ToString(), out var color))
            _borderPreview.Background = new SolidColorBrush(color);
    }

    private void UpdatePinPreview()
    {
        if (TryParseColor(_pinColorHex.Text, out var color))
        {
            _pinPreview.Background = new SolidColorBrush(color);
            _pinPreview.BorderBrush = (Brush)FindResource("ShotBorder");
        }
        else
        {
            _pinPreview.Background = Brushes.Transparent;
            _pinPreview.BorderBrush = (Brush)FindResource("ShotDanger");
        }
    }

    private StackPanel Section(StackPanel parent, string icon, string title, string subtitle)
    {
        var body = new StackPanel();
        var headingRow = new StackPanel { Orientation = Orientation.Horizontal };
        headingRow.Children.Add(WindowAppearance.CreateIconBadge(icon, 24, 14));
        headingRow.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        body.Children.Add(headingRow);
        body.Children.Add(new TextBlock { Text = subtitle, TextWrapping = TextWrapping.Wrap, FontSize = 11,
            Foreground = (Brush)FindResource("ShotMuted"), Margin = new Thickness(0, 3, 0, 6) });
        parent.Children.Add(new Border { Background = (Brush)FindResource("ShotSurface"), BorderBrush = (Brush)FindResource("ShotBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 11, 12, 11), Margin = new Thickness(0, 0, 0, 6), Child = body });
        return body;
    }

    private void AddBorderColor(string label, string color)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new Ellipse { Width = 13, Height = 13, Fill = (Brush)new BrushConverter().ConvertFromString(color)!, Stroke = new SolidColorBrush(Color.FromArgb(0x40, 0, 0, 0)), StrokeThickness = 0.8, Margin = new Thickness(0, 0, 9, 0) });
        row.Children.Add(new TextBlock { Text = label });
        _borderColor.Items.Add(new ComboBoxItem { Tag = color, Content = row });
    }

    private static void CaptureKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        e.Handled = true;
        if (key == Key.Back) { ((TextBox)sender).Text = ""; return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        var parts = new List<string>();
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");
        var name = key is >= Key.D0 and <= Key.D9 ? ((int)(key - Key.D0)).ToString() : key.ToString();
        parts.Add(name);
        var text = string.Join("+", parts);
        if (HotkeyGesture.TryParse(text, out var gesture)) ((TextBox)sender).Text = gesture!.Display;
        else
        {
            var message = "该按键暂不支持，请使用字母、数字、F1–F24 或常用功能键。";
            var owner = Window.GetWindow((DependencyObject)sender);
            if (owner is not null) MessageBox.Show(owner, message, "EasyShot");
            else MessageBox.Show(message, "EasyShot");
        }
    }

    internal void CaptureRegisteredHotkey(HotkeyGesture gesture)
    {
        var box = _keys.Values.FirstOrDefault(b => b.IsKeyboardFocusWithin && b.IsEnabled);
        if (box is not null) box.Text = gesture.Display;
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        var next = new AppConfig { SaveDirectory = _directory.Text.Trim(), AutoStart = _autostart.IsChecked == true, CopyOnSave = _copy.IsChecked == true,
            SelectionBorderColor = ((ComboBoxItem)_borderColor.SelectedItem).Tag.ToString()!,
            PinBorderColor = _pinColorHex.Text.Trim().ToUpperInvariant(),
            Hotkeys = _keys.ToDictionary(x => x.Key, x => string.IsNullOrWhiteSpace(x.Value.Text) ? null : x.Value.Text) };
        if (string.IsNullOrWhiteSpace(next.SaveDirectory)) { MessageBox.Show(this, "请输入保存目录。", "EasyShot"); return; }
        if (next.PinBorderColor.Length != 7 || next.PinBorderColor[0] != '#' ||
            !int.TryParse(next.PinBorderColor[1..], NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out _))
        { MessageBox.Show(this, "贴图框线颜色应为 #RRGGBB，例如 #007AFF。", "颜色无效"); return; }
        try
        {
            if (!Path.IsPathFullyQualified(next.SaveDirectory)) { MessageBox.Show(this, "保存目录必须是完整路径。", "EasyShot"); return; }
            next.SaveDirectory = Path.GetFullPath(next.SaveDirectory);
        }
        catch (Exception ex) { MessageBox.Show(this, $"保存目录无效：{ex.Message}", "EasyShot"); return; }
        var gestures = new HashSet<HotkeyGesture>();
        foreach (var entry in next.Hotkeys)
        {
            if (entry.Value is null) continue;
            if (!HotkeyGesture.TryParse(entry.Value, out var gesture) || gesture is null || !gestures.Add(gesture))
            { MessageBox.Show(this, "快捷键无效或重复。", "EasyShot"); return; }
        }
        var error = _apply(next);
        if (error is not null) { MessageBox.Show(this, error, "设置失败"); return; }
        Close();
    }
}
