using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using GameCont.Models;
using GameCont.Plugins;
using GameCont.Services;
using GameCont.Services.Plugins;

namespace GameCont;

public partial class MainWindow : Window
{
    /// <summary>今の画面の構成の番号。最初から入っていた機能をプラグインに分けたら上げ、更新した人に追加を勧める</summary>
    const int CurrentLayout = 2;

    /// <summary>以前は最初から入っていた、画面の機能のプラグイン（ID と名前）</summary>
    static readonly (string Id, string Name)[] FormerlyBuiltIn =
        [("view-cards", "カード"), ("search", "検索"), ("tag-filter", "絞り込み"), ("filter-sets", "フィルターセット")];

    readonly PluginManager _plugins = new(Path.Combine(AppPaths.DataDirectory, "plugins"));
    readonly LibraryService _library;
    readonly AppSettings _settings;
    readonly FilterList _filters;
    readonly ICollectionView _view;
    string? _shownView;
    bool _updating;
    bool _fetchingTags;

    public MainWindow()
    {
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);

        _plugins.LoadAll();
        _library = new LibraryService(_plugins);
        _library.Load();
        _settings = LibraryStore.LoadSettings() ?? new AppSettings();
        _filters = new FilterList(() => _library.Games, _library.AllTags, RefreshList, OnFilterFailed);
        _library.SavedTags = () => _filters.SavedTags;
        _view = CollectionViewSource.GetDefaultView(_library.Games);
        _view.Filter = o => _filters.Matches((Game)o);
        Closing += (_, _) => _filters.OnClosing();

        // ダブルクリックは、一覧の行が選択のために処理済みにしたあとでも受け取る
        ViewHost.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(ViewHost_MouseLeftButtonDown), handledEventsToo: true);
        OnPluginsChanged();
        Loaded += async (_, _) =>
        {
            OfferPlugins();
            await RescanAsync();
            await FetchTagsAsync();
        };
    }

    // ---- プラグイン ----

    bool OpenPluginManager(Func<PluginManifest, bool>? wanted = null)
    {
        var dialog = new PluginManagerWindow(_plugins, wanted) { Owner = this };
        dialog.ShowDialog();
        if (dialog.Changed) OnPluginsChanged();
        return dialog.Changed;
    }

    async void Plugins_Click(object sender, RoutedEventArgs e)
    {
        if (!OpenPluginManager()) return;
        await RescanAsync();
        await FetchTagsAsync();
    }

    /// <summary>以前の版から更新して最初の起動で、今まで使えていてプラグインに移った機能の追加を勧める</summary>
    void OfferPlugins()
    {
        if (_settings.Layout >= CurrentLayout) return;
        _settings.Layout = CurrentLayout; // 次からは出さない
        LibraryStore.SaveSettings(_settings);
        if (_library.Games.Count == 0) return; // 初めて使う人には勧めない

        var missing = FormerlyBuiltIn.Where(p => _plugins.Installed.All(i => i.Manifest.Id != p.Id)).ToList();
        var stores = _library.Games.Where(g => !g.IsManual && !_library.IsScanned(g)).Select(g => g.Platform).Distinct().ToList();
        if (File.Exists(Path.Combine(AppPaths.DataDirectory, "igdb.dat")) && _plugins.Metadata == null) missing.Add(("igdb", "IGDB"));
        if (missing.Count + stores.Count == 0) return;

        var answer = MessageBox.Show(this,
            "以前の版で使えていた次の機能は、必要なものだけを追加する「プラグイン」になりました。\n\n"
            + string.Join("、", missing.Select(p => p.Name).Concat(stores))
            + "\n\nライブラリや設定、保存したフィルターセットは残っています。今すぐダウンロードして追加しますか？\n（あとから「プラグイン」で追加や削除ができます）",
            "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (answer != MessageBoxResult.Yes) return;
        OpenPluginManager(p => missing.Any(m => m.Id == p.Id) || (p.Category == "store" && stores.Contains(p.Name)));
    }

    /// <summary>プラグインの増減に合わせて、画面の部品と対応アプリの表示を作り直す</summary>
    void OnPluginsChanged()
    {
        var platforms = _plugins.Scanners.Select(s => s.Platform).ToList();
        PlatformsText.Text = platforms.Count > 0 ? string.Join("・", platforms) + " に対応" : "";
        PlatformsText.Visibility = platforms.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _filters.Update(_plugins.Filters.ToList());
        PlaceFilters();

        ViewSwitcher.Children.Clear();
        foreach (var (key, view) in _plugins.Views)
        {
            var button = new RadioButton
            {
                Tag = key, Content = new TextBlock { Text = view.Glyph }, ToolTip = view.Name,
                Style = (Style)FindResource("ChipRadio"), GroupName = "View",
            };
            button.Checked += (_, _) =>
            {
                if (_shownView != key) ShowView(key, save: true);
            };
            ViewSwitcher.Children.Add(button);
        }
        ViewSwitcher.Visibility = ViewSwitcher.Children.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        ShowView(_settings.View);
        RefreshAll();
    }

    // ---- 検索や絞り込みの部品 ----

    void PlaceFilters()
    {
        void Place(Panel panel, FilterPlacement placement)
        {
            var views = _filters.ViewsAt(placement).ToList();
            if (panel.Children.Cast<FrameworkElement>().SequenceEqual(views)) return; // 入力中の部品を外さない
            panel.Children.Clear();
            foreach (var view in views)
            {
                if (panel is DockPanel) DockPanel.SetDock(view, Dock.Top);
                panel.Children.Add(view);
            }
        }
        Place(SidebarFilters, FilterPlacement.Sidebar);
        Place(HeaderFilters, FilterPlacement.Header);
        Place(BarFilters, FilterPlacement.Bar);
    }

    /// <summary>部品が例外を出して外された。一覧を絞り込んでいる途中のこともあるので、画面はあとで直す</summary>
    void OnFilterFailed(string reason) => Dispatcher.BeginInvoke(() =>
    {
        PlaceFilters();
        RefreshAll();
        StatusText.Text = $"絞り込みのプラグインでエラーが起きたため、止めました: {reason}";
    });

    // ---- ビュー ----

    /// <summary>ビューを切り替える。無くなったビューや作れなかったビューの代わりに、ほかのビューを出す。1 つも無ければ何も出さない</summary>
    void ShowView(string selected, bool save = false)
    {
        _view.SortDescriptions.Clear(); // 前のビューの並べ替えを残さない
        _view.SortDescriptions.Add(new SortDescription(nameof(Game.DisplayName), ListSortDirection.Ascending));

        _shownView = null;
        FrameworkElement? content = null;
        foreach (var (key, view) in _plugins.Views.OrderByDescending(v => v.Key == selected))
        {
            try
            {
                content = view.Create(new GameViewHost(key, _settings, _view, Launch, ToggleFavorite));
                _shownView = key;
                break;
            }
            catch (Exception ex)
            {
                StatusText.Text = $"ビュー「{view.Name}」を表示できませんでした: {ex.Message}";
            }
        }
        ViewHost.Content = content;
        foreach (var button in ViewSwitcher.Children.OfType<RadioButton>()) button.IsChecked = (string)button.Tag == _shownView;

        if (!save || _shownView == null) return;
        _settings.View = _shownView;
        LibraryStore.SaveSettings(_settings);
    }

    /// <summary>マウスの下にあるゲーム。ビューの部品の DataContext から分かる</summary>
    static Game? GameAt(object source) =>
        ((source as FrameworkElement)?.DataContext ?? (source as FrameworkContentElement)?.DataContext) as Game;

    void ViewHost_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && !IsInButton(e.OriginalSource as DependencyObject)) Launch(GameAt(e.OriginalSource));
    }

    static bool IsInButton(DependencyObject? element)
    {
        // 文字（Run など）は VisualTreeHelper でたどれないので、論理ツリーで親を探す
        for (; element != null; element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
            if (element is ButtonBase) return true;
        return false;
    }

    void ViewHost_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (GameAt(e.OriginalSource) is { } game) ViewHost.ContextMenu.DataContext = game;
        else e.Handled = true; // ゲームの無いところではメニューを出さない
    }

    // ---- 表示 ----

    /// <summary>ゲームかタグが変わったときに、画面全体を更新する</summary>
    void RefreshAll()
    {
        AllCountText.Text = _library.Games.Count(g => !g.IsHidden).ToString();
        _filters.OnLibraryChanged();
        RefreshList();
    }

    /// <summary>一覧を絞り込み直す</summary>
    void RefreshList()
    {
        if (_updating) return; // 部品が OnFiltersChanged の中から呼んでも、繰り返さない
        _updating = true;
        try
        {
            _view.Refresh();
            _filters.OnFiltersChanged();
            UpdateHeader();
        }
        finally
        {
            _updating = false;
        }
    }

    void UpdateHeader()
    {
        var title = _filters.Title;
        TitleText.Text = title ?? "すべてのゲーム";
        AllItem.IsSelected = title == null;
        var count = _view.Cast<object>().Count();

        var hasView = _shownView != null;
        CountText.Text = hasView ? $"{count} 本" : "";
        var needsStore = _library.Games.Count == 0 && !_plugins.Scanners.Any();
        EmptyState.Visibility = count == 0 || !hasView ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = !hasView
            ? "ゲームの一覧を表示するビューがありません。\n「カード」などのビューを、プラグインで追加してください。"
            : _library.Games.Count > 0
                ? "条件に一致するゲームはありません。"
                : needsStore
                    ? "まだゲームがありません。\n実行ファイルやショートカットをここにドラッグ＆ドロップして追加してください。\nSteam などのゲームは、プラグインを追加すると自動で見つかります。"
                    : "まだゲームがありません。\n「再スキャン」でインストール済みのゲームを検出するか、\n実行ファイルやショートカットをここにドラッグ＆ドロップして追加してください。";
        EmptyPluginsButton.Visibility = !hasView || needsStore ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- 起動 ----

    void Launch(Game? game)
    {
        if (game == null) return;
        if (game.IsRunning)
        {
            StatusText.Text = $"{game.DisplayName} は既に起動中です";
            return;
        }

        try
        {
            var process = GameLauncher.Launch(game);
            game.LastPlayed = DateTime.Now;
            game.PlayCount++;
            StatusText.Text = $"{game.DisplayName} を起動しました";
            if (process != null) TrackPlaytime(game, process);
            _library.Save();
            RefreshAll();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"「{game.DisplayName}」の起動に失敗しました。\n\n{ex.Message}", "GameCont",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>直接起動したプロセスの終了を待ってプレイ時間を加算する</summary>
    void TrackPlaytime(Game game, Process process)
    {
        var started = DateTime.Now;
        try
        {
            process.EnableRaisingEvents = true;
        }
        catch
        {
            process.Dispose();
            return;
        }

        game.IsRunning = true;
        // Exited は Process のロックを持ったまま呼ばれる。Invoke で待つと、Dispose がロックを待って固まる
        process.Exited += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            var elapsed = DateTime.Now - started;
            game.IsRunning = false;
            game.PlaySeconds += (long)elapsed.TotalSeconds;
            _library.Save();
            StatusText.Text = $"{game.DisplayName} を終了しました";
            process.Dispose();
        });
    }

    // ---- スキャン / タグ取得 / 追加 ----

    async Task RescanAsync()
    {
        if (!_plugins.Scanners.Any())
        {
            StatusText.Text = "ゲームを自動で見つけるには、「プラグイン」から Steam などを追加してください";
            return;
        }
        RescanButton.IsEnabled = false;
        StatusText.Text = "インストール済みのゲームをスキャンしています...";
        try
        {
            var result = await _library.ScanAsync();
            var message = $"スキャン完了：{result.Found} 本を検出（新規 {result.Added} 本、削除 {result.Removed} 本）";
            if (result.Errors.Count > 0) message += "　⚠ " + string.Join(" / ", result.Errors);
            StatusText.Text = message;
        }
        catch (Exception ex)
        {
            StatusText.Text = "スキャンに失敗しました: " + ex.Message;
        }
        finally
        {
            RescanButton.IsEnabled = true;
            RefreshAll();
        }
    }

    /// <summary>まだ取得していないゲームのタグを取得する（IGDB などのプラグインが無いか、未設定なら何もしない）</summary>
    async Task FetchTagsAsync()
    {
        if (_plugins.Metadata is not { IsConfigured: true } metadata || _fetchingTags) return;
        _fetchingTags = true;
        try
        {
            var progress = new Progress<string>(message => StatusText.Text = message);
            var found = await metadata.FetchAsync(_library.Games.ToList(), progress);
            _library.Save();
            if (found > 0) StatusText.Text = $"{metadata.Name} から {found} 本のタグを取得しました";
            else if (StatusText.Text.StartsWith(metadata.Name + ":", StringComparison.Ordinal)) StatusText.Text = $"{metadata.Name}: 新しく取得するタグはありませんでした";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"{metadata.Name} からタグを取得できませんでした: {ex.Message}";
        }
        finally
        {
            _fetchingTags = false;
            RefreshAll();
        }
    }

    void OpenEditor(Game? game, string? presetPath)
    {
        var dialog = new EditGameWindow(game, presetPath, _library, _plugins.Metadata) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        if (game == null && dialog.Result != null)
        {
            _library.Add(dialog.Result);
            StatusText.Text = $"{dialog.Result.DisplayName} を追加しました";
        }
        else
        {
            _library.Save();
        }
        RefreshAll();
    }

    // ---- イベント ----

    static Game? GameOf(object sender) => (sender as FrameworkElement)?.DataContext as Game;

    void AllItem_Selected(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        _filters.OnAllGamesSelected();
        RefreshList();
    }

    void TagManager_Click(object sender, RoutedEventArgs e)
    {
        new TagManagerWindow(_library, RefreshAll) { Owner = this }.ShowDialog();
    }

    void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    async void Rescan_Click(object sender, RoutedEventArgs e)
    {
        await RescanAsync();
        await FetchTagsAsync();
    }

    void AddGame_Click(object sender, RoutedEventArgs e) => OpenEditor(null, null);

    void Launch_Click(object sender, RoutedEventArgs e) => Launch(GameOf(sender));

    void ToggleFavorite_Click(object sender, RoutedEventArgs e) => ToggleFavorite(GameOf(sender));

    void ToggleFavorite(Game? game)
    {
        if (game == null) return;
        game.IsFavorite = !game.IsFavorite;
        _library.Save();
        RefreshAll();
    }

    void ToggleHidden_Click(object sender, RoutedEventArgs e)
    {
        if (GameOf(sender) is not { } game) return;
        game.IsHidden = !game.IsHidden;
        _library.Save();
        RefreshAll();
    }

    void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (GameOf(sender) is not { } game) return;
        var dir = game.InstallPath;
        if (!Directory.Exists(dir) && game.ExecutablePath != null) dir = Path.GetDirectoryName(game.ExecutablePath);
        if (Directory.Exists(dir))
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        else
            StatusText.Text = $"{game.DisplayName} のインストールフォルダが見つかりません";
    }

    void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (GameOf(sender) is { } game) OpenEditor(game, null);
    }

    void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (GameOf(sender) is not { } game) return;

        if (_library.IsScanned(game))
        {
            var answer = MessageBox.Show(this,
                $"「{game.DisplayName}」は {game.Platform} から自動検出されたため、削除しても再スキャンで再び表示されます。\n代わりに非表示にしますか？",
                "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            game.IsHidden = true;
            _library.Save();
        }
        else
        {
            var answer = MessageBox.Show(this, $"「{game.DisplayName}」をライブラリから削除しますか？\n（ゲーム本体は削除されません）",
                "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            _library.Remove(game);
        }
        RefreshAll();
    }

    void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        foreach (var file in files.Where(File.Exists).Take(10))
            OpenEditor(null, file);
    }

    async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F5 || !RescanButton.IsEnabled) return;
        e.Handled = true;
        await RescanAsync();
        await FetchTagsAsync();
    }
}
