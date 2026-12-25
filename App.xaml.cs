using System.Windows;
using System.Windows.Threading;

namespace GameCont;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandledException;
        base.OnStartup(e);
    }

    static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"予期しないエラーが発生しました。\n\n{e.Exception.Message}", "GameCont",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
