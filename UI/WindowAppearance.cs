using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using EasyShot.Core;

namespace EasyShot.UI;

// 仅调整系统标题栏配色（Windows 11），保留系统关闭/最小化/最大化按钮。
internal static class WindowAppearance
{
    public static Border CreateIconBadge(string icon, double size, double iconSize)
    {
        var view = ShotIconExtension.Create(icon, (Brush)Application.Current.FindResource("ShotAccent"));
        view.Width = iconSize;
        view.Height = iconSize;
        return new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.28),
            Background = (Brush)Application.Current.FindResource("ShotAccentSoft"),
            VerticalAlignment = VerticalAlignment.Center, Child = view
        };
    }

    public static void UseLightGreenTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            if (Environment.OSVersion.Version.Build < 22000) return;
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            var caption = ColorRef(Color.FromRgb(0xF1, 0xFA, 0xF4));
            var text = ColorRef(Color.FromRgb(0x17, 0x33, 0x26));
            NativeMethods.DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            NativeMethods.DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
        };
    }

    private static int ColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);
}
