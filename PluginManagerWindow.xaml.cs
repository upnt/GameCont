using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using GameCont.Plugins;
using GameCont.Services;
using GameCont.Services.Plugins;
using Microsoft.Win32;

namespace GameCont;

/// <summary>プラグインの一覧の 1 行。入っているものと、配布されているものを ID でまとめる</summary>
public sealed class PluginRow(InstalledPlugin? installed, PluginManifest? available)
{
    static readonly string[] Categories = ["store", "view", "metadata"];

    PluginManifest Shown => installed?.Manifest is { Version.Length: > 0 } manifest ? manifest : available ?? installed!.Manifest;

    public InstalledPlugin? Installed => installed;
    public PluginManifest? Available => available;

    public string Name => Shown.Name;
    public string Description => Shown.Description;
    public string Details => string.Join("　", new[]
    {
        Shown.Version.Length > 0 ? "v" + Shown.Version : "", Shown.Author, IsInstalled ? "インストール済み" : "",
    }.Where(s => s.Length > 0));

    public bool IsInstalled => installed != null;
    public bool HasSettings => Settings != null;
    public IPluginSettings? Settings => installed?.Features.OfType<IPluginSettings>().FirstOrDefault();
    bool IsUsable => available is { IncompatibleReason: null };
    public bool CanInstall => installed == null && IsUsable;
    public bool CanUpdate => installed != null && IsUsable && (installed.Manifest.Version.Length == 0 || available!.IsNewerThan(installed.Manifest));

    public string Status =>
        installed?.Error is { } error ? "⚠ " + error
        : installed is { NeedsRestart: true } ? "GameCont を起動し直すと、新しい版に切り替わります"
        : CanUpdate ? $"v{available!.Version} に更新できます"
        : installed == null || available?.IsNewerThan(installed.Manifest) == true ? available?.IncompatibleReason ?? ""
        : "";

    public int CategoryOrder => Array.IndexOf(Categories, Shown.Category) is >= 0 and var i ? i : Categories.Length;

    public string CategoryLabel => CategoryOrder switch
    {
        0 => "対応アプリ",
        1 => "ビュー（一覧の見せ方）",
        2 => "ゲームの情報",
        _ => "その他",
    };
}

/// <summary>プラグインのインストール、更新、削除をする画面</summary>
public partial class PluginManagerWindow : Window
{
    readonly PluginManager _plugins;
    readonly PluginCatalog _catalog = PluginCatalog.Default;
    readonly CancellationTokenSource _closed = new();
    IReadOnlyList<PluginManifest> _available = [];

    /// <summary>プラグインが増減したか、設定が変わった可能性があるか</summary>
    public bool Changed { get; private set; }

    public PluginManagerWindow(PluginManager plugins)
    {
        _plugins = plugins;
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        ShowRows();
        Loaded += async (_, _) => await ReloadAsync();
        Closed += (_, _) => _closed.Cancel(); // 閉じたあとにインストールが進まないようにする
    }

    void ShowRows()
    {
        var installed = _plugins.Installed.ToDictionary(p => p.Manifest.Id);
        var available = _available.DistinctBy(p => p.Id).ToDictionary(p => p.Id);
        var rows = available.Keys.Union(installed.Keys)
            .Select(id => new PluginRow(installed.GetValueOrDefault(id), available.GetValueOrDefault(id)))
            .OrderBy(r => r.CategoryOrder) // 同じ種類の中は、配布元の並びのまま
            .ToList();
        var view = new ListCollectionView(rows);
        view.GroupDescriptions!.Add(new PropertyGroupDescription(nameof(PluginRow.CategoryLabel)));
        PluginList.ItemsSource = view;
    }

    async Task ReloadAsync() => await RunAsync("配布元の一覧を取得しています...", async () =>
    {
        _available = await _catalog.FetchAsync(_closed.Token);
        return "";
    }, "一覧を取得できませんでした。");

    /// <summary>ボタンを止めて処理を行い、結果か失敗の理由を下に出す</summary>
    async Task RunAsync(string progress, Func<Task<string>> action, string failure)
    {
        PluginList.IsEnabled = FileButton.IsEnabled = ReloadButton.IsEnabled = false;
        ShowMessage(progress);
        try
        {
            ShowMessage(await action());
        }
        catch (OperationCanceledException)
        {
            // 画面を閉じた
        }
        catch (Exception ex)
        {
            ShowMessage(failure + ex.Message, isError: true);
        }
        finally
        {
            PluginList.IsEnabled = FileButton.IsEnabled = ReloadButton.IsEnabled = true;
            ShowRows();
        }
    }

    void ShowMessage(string message, bool isError = false)
    {
        MessageText.Text = message;
        MessageText.Foreground = isError ? Brushes.Salmon : (Brush)FindResource("MutedBrush");
    }

    string Install(Stream zip, PluginManifest? expected)
    {
        var plugin = _plugins.Install(zip, expected);
        Changed = true;
        return plugin.Error != null ? "" // 理由は行に出る
            : plugin.NeedsRestart ? $"{plugin.Manifest.Name} を更新しました。GameCont を起動し直すと切り替わります。"
            : plugin.Features.OfType<IPluginSettings>().Any() ? $"{plugin.Manifest.Name} を追加しました。「設定...」から使えるようにしてください。"
            : $"{plugin.Manifest.Name} を追加しました。";
    }

    static PluginRow? RowOf(object sender) => (sender as FrameworkElement)?.DataContext as PluginRow;

    async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender)?.Available is not { } plugin) return;
        await RunAsync($"{plugin.Name} をダウンロードしています...", async () =>
        {
            var zip = await _catalog.DownloadAsync(plugin, _closed.Token);
            _closed.Token.ThrowIfCancellationRequested();
            return Install(new MemoryStream(zip), plugin);
        }, "インストールできませんでした。");
    }

    async void InstallFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "プラグインを選択", Filter = "GameCont のプラグイン (*.zip)|*.zip" };
        if (dialog.ShowDialog(this) != true) return;
        var answer = MessageBox.Show(this,
            $"「{Path.GetFileName(dialog.FileName)}」を追加しますか？\n\nプラグインは、この PC のファイルの読み書きや通信など、あなたと同じことができます。作った人を信頼できるときだけ追加してください。",
            "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        await RunAsync("追加しています...", async () =>
        {
            using var zip = new MemoryStream(await File.ReadAllBytesAsync(dialog.FileName, _closed.Token));
            return Install(zip, null);
        }, "追加できませんでした。");
    }

    async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender)?.Installed is not { } plugin) return;
        var note = plugin.Features.OfType<IGameScanner>().Any()
            ? "\n\n見つけたゲームはライブラリに残り、起動もできますが、インストールや削除は反映されなくなります。" : "";
        var answer = MessageBox.Show(this, $"プラグイン「{plugin.Manifest.Name}」を削除しますか？{note}",
            "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        await RunAsync("削除しています...", () =>
        {
            _plugins.Uninstall(plugin.Manifest.Id);
            Changed = true;
            return Task.FromResult($"{plugin.Manifest.Name} を削除しました。");
        }, "削除できませんでした。");
    }

    void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender)?.Settings is not { } settings) return;
        Changed = true;
        try { settings.ShowSettings(this); }
        catch (Exception ex) { ShowMessage("設定を開けませんでした。" + ex.Message, isError: true); }
    }

    async void Reload_Click(object sender, RoutedEventArgs e) => await ReloadAsync();
}
