using System.Diagnostics;
using System.Windows;
using GameCont.Services;

namespace GameCont;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        VersionText.Text = "バージョン " + (FileVersionInfo.GetVersionInfo(Environment.ProcessPath!).ProductVersion?.Split('+')[0] ?? "不明");
    }
}
