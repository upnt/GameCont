using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GameCont.Services;

public static class WindowTheme
{
    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    /// <summary>タイトルバーをダークモードにする（Windows 10 20H1 以降）</summary>
    public static void UseDarkTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            var enabled = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
        };
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
