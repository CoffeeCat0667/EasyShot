using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EasyShot.UI;

namespace EasyShot.Qr;

internal sealed class QrResultWindow : Window
{
    private readonly BitmapSource _image;
    private readonly StackPanel _results = new();
    private readonly TextBlock _status = new() { Text = "正在识别二维码和条形码…", FontSize = 12 };

    public QrResultWindow(BitmapSource image)
    {
        _image = image;
        Title = "EasyShot 二维码 / 条形码识别";
        Width = 620;
        Height = 450;
        MinWidth = 460;
        MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = (Brush)FindResource("ShotBackground");
        Foreground = (Brush)FindResource("ShotText");
        FontFamily = (FontFamily)FindResource("ShotFont");
        FontSize = 13;
        Resources.Add(typeof(ScrollBar), FindResource("ShotScrollBar"));
        Resources.Add(typeof(ToolTip), FindResource("ShotToolTip"));
        WindowAppearance.UseLightGreenTitleBar(this);
        _status.Foreground = (Brush)FindResource("ShotMuted");
        _status.Margin = new Thickness(0, 4, 0, 12);
        var panel = new DockPanel { Margin = new Thickness(18, 16, 18, 16) };
        var top = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(WindowAppearance.CreateIconBadge("Qr", 28, 16));
        titleRow.Children.Add(new TextBlock { Text = "识别结果", FontSize = 15, FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("ShotText"), Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        top.Children.Add(titleRow);
        top.Children.Add(_status);
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        panel.Children.Add(new ScrollViewer { Content = _results, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = panel;
        Loaded += async (_, _) =>
        {
            try
            {
                var codes = await Task.Run(() => QrDecoder.Decode(_image));
                if (!IsVisible) return;
                _status.Text = codes.Count == 0 ? "未识别到二维码或条形码。" : $"识别到 {codes.Count} 个码：";
                for (var i = 0; i < codes.Count; i++)
                {
                    var code = codes[i];
                    var entry = new Border { Background = (Brush)FindResource("ShotSurface"),
                        BorderBrush = (Brush)FindResource("ShotBorder"), BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10) };
                    var entryPanel = new StackPanel();
                    var label = new TextBlock { Text = $"{i + 1}. {code.Format}", FontWeight = FontWeights.SemiBold,
                        Foreground = (Brush)FindResource("ShotAccent"), Margin = new Thickness(0, 0, 0, 8) };
                    DockPanel.SetDock(label, Dock.Top);
                    entryPanel.Children.Add(label);
                    var value = new TextBox { Text = code.Text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                        Style = (Style)FindResource("ShotTextBox"),
                        VerticalContentAlignment = VerticalAlignment.Top, AcceptsReturn = true, MaxHeight = 160,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
                    entryPanel.Children.Add(value);
                    var copy = new Button { Content = "复制", HorizontalAlignment = HorizontalAlignment.Right,
                        Style = (Style)FindResource("ShotButton"), Margin = new Thickness(0, 9, 0, 0), Padding = new Thickness(12, 5, 12, 5) };
                    copy.Click += (_, _) =>
                    {
                        try { Clipboard.SetText(code.Text); }
                        catch (Exception ex) { MessageBox.Show(this, $"复制识别结果失败：{ex.Message}", "EasyShot"); }
                    };
                    entryPanel.Children.Add(copy);
                    entry.Child = entryPanel;
                    _results.Children.Add(entry);
                }
            }
            catch (Exception ex) { if (IsVisible) _status.Text = $"识别失败：{ex.Message}"; }
        };
    }
}
