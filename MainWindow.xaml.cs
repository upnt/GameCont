using System.Collections.ObjectModel;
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
    static readonly IGameView StandardView = new CardGameView();

    readonly PluginManager _plugins = new(Path.Combine(AppPaths.DataDirectory, "plugins"));
    readonly LibraryService _library;
    readonly AppSettings _settings;
    readonly bool _isUpgraded; // プラグインに分かれる前の版から更新して、初めて起動したか
    readonly ICollectionView _view;
    readonly ObservableCollection<TagPickerItem> _chips = [];
    List<TagPickerItem> _pickerItems = [];
    DateTime _popupClosedAt;
    TreeItem _allItem = TreeItem.All([]);
    List<TreeItem> _treeItems = [];
    TreeItem _selected;
    string _selectedKey = "all";
    string _shownView = "";
    bool _updatingFilters;
    FilterSet? _pressedNode; // 左ボタンを押したフィルターセット（まだドラッグになっていない）
    Point _pressedAt;
    FilterSet? _draggedNode;
    bool _fetchingTags;

    public MainWindow()
    {
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);

        _plugins.LoadAll();
        _library = new LibraryService(_plugins);
        _library.Load();
        var settings = LibraryStore.LoadSettings();
        _settings = settings ?? new AppSettings();
        _isUpgraded = settings == null && _plugins.Installed.Count == 0
                      && (_library.Games.Any(g => !g.IsManual) || File.Exists(Path.Combine(AppPaths.DataDirectory, "igdb.dat")));
        _selected = _allItem;
        _view = CollectionViewSource.GetDefaultView(_library.Games);
        _view.Filter = o => Matches((Game)o);
        ChipList.ItemsSource = _chips;
        Closing += (_, _) => _library.SaveForest(); // 開閉状態を保存する
        QuickPicker.Hint = "クリックで「含む」、右クリックで「含まない」。もう一度押すと解除します。数字は選んだときに残る本数です。";
        QuickPicker.ItemInvoked += QuickPicker_ItemInvoked;

        // ダブルクリックは、一覧の行が選択のために処理済みにしたあとでも受け取る
        ViewHost.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(ViewHost_MouseLeftButtonDown), handledEventsToo: true);
        OnPluginsChanged();
        RefreshAll();
        Loaded += async (_, _) =>
        {
            if (_isUpgraded) OfferPlugins();
            await RescanAsync();
            await FetchTagsAsync();
        };
    }

    // ---- プラグインとビュー ----

    bool OpenPluginManager()
    {
        var dialog = new PluginManagerWindow(_plugins) { Owner = this };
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

    /// <summary>以前の版で使えていた機能がプラグインに移ったことを、更新して最初の起動で知らせる</summary>
    void OfferPlugins()
    {
        LibraryStore.SaveSettings(_settings); // 次からは出さない
        var answer = MessageBox.Show(this,
            "Steam などへの対応と IGDB の連携は、必要なものだけを追加する「プラグイン」になりました。\n\n"
            + "今のライブラリはそのまま使えますが、新しく入れたゲームを自動で見つけるには、プラグインの追加が必要です。今すぐ追加しますか？",
            "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (answer == MessageBoxResult.Yes) OpenPluginManager();
    }

    /// <summary>プラグインの増減に合わせて、ビューの切り替えボタンと対応アプリの表示を作り直す</summary>
    void OnPluginsChanged()
    {
        var platforms = _plugins.Scanners.Select(s => s.Platform).ToList();
        PlatformsText.Text = platforms.Count > 0 ? string.Join("・", platforms) + " に対応" : "";
        PlatformsText.Visibility = platforms.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        ViewSwitcher.Children.Clear();
        foreach (var (key, view) in AllViews())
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
        ShowView(_settings.View);
    }

    /// <summary>標準のカード（キーは空）と、プラグインのビュー</summary>
    IEnumerable<(string Key, IGameView View)> AllViews() => _plugins.Views.Prepend(("", StandardView));

    /// <summary>ビューを切り替える。無くなったビューや作れなかったビューの代わりに、標準のカードを出す</summary>
    void ShowView(string key, bool save = false)
    {
        var view = AllViews().Where(v => v.Key == key).Select(v => v.View).FirstOrDefault();
        if (view == null) (key, view) = ("", StandardView);

        _view.SortDescriptions.Clear(); // 前のビューの並べ替えを残さない
        _view.SortDescriptions.Add(new SortDescription(nameof(Game.DisplayName), ListSortDirection.Ascending));
        try
        {
            ViewHost.Content = view.Create(new GameViewHost(key, _settings, _view, Launch, ToggleFavorite));
        }
        catch (Exception ex) when (view != StandardView)
        {
            ShowView("");
            StatusText.Text = $"ビュー「{view.Name}」を表示できませんでした: {ex.Message}";
            return;
        }
        _shownView = key;
        foreach (var button in ViewSwitcher.Children.OfType<RadioButton>()) button.IsChecked = (string)button.Tag == key;

        if (!save) return;
        _settings.View = key;
        LibraryStore.SaveSettings(_settings);
    }

    /// <summary>マウスの下にあるゲーム。ビューの部品の DataContext から分かる</summary>
    static Game? GameAt(object source) =>
        ((source as FrameworkElement)?.DataContext ?? (source as FrameworkContentElement)?.DataContext) as Game;

    void ViewHost_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && !IsInButton(e.OriginalSource as DependencyObject)) Launch(GameAt(e.OriginalSource));
    }

    void ViewHost_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (GameAt(e.OriginalSource) is { } game) ViewHost.ContextMenu.DataContext = game;
        else e.Handled = true; // ゲームの無いところではメニューを出さない
    }

    // ---- 表示 ----

    bool Matches(Game game) => MatchesFilters(game, _chips) && MatchesSearch(game);

    bool MatchesSearch(Game game)
    {
        var query = SearchBox.Text.Trim();
        return query.Length == 0
               || game.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || game.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    /// <summary>選択中のフィルターセットに当てはまり、絞り込みのチップも満たすか</summary>
    bool MatchesFilters(Game game, IEnumerable<TagPickerItem> chips)
    {
        var quick = QuickFilter(chips);

        // 「すべて」と木そのものでは非表示のゲームを除く（絞り込みで「非表示」を含めたときだけ出す）
        var inSelected = ShowsAllGames
            ? !game.IsHidden || quick.IncludesHidden
            : _selected.Games.Contains(game);
        if (!inSelected) return false;

        return quick.Conditions.Count == 0 || quick.MatchesConditions(game);
    }

    /// <summary>絞り込みのチップを、すべてを満たすフィルターセットの条件に変換する</summary>
    static FilterSet QuickFilter(IEnumerable<TagPickerItem> chips) => new()
    {
        MatchAll = true,
        Conditions = chips.Select(c => new FilterCondition
        {
            Tags = [c.Tag],
            Operator = c.State == TagPickState.Excluded ? ConditionOperator.None : ConditionOperator.Any,
        }).ToList(),
    };

    void RefreshAll()
    {
        RefreshFilters();
        _view.Refresh();
        UpdateHeader();
    }

    /// <summary>フィルターセットの木を適用し直し、サイドバーを作り直す（選択は Key で保つ）</summary>
    void RefreshFilters()
    {
        _updatingFilters = true;
        try
        {
            _allItem = TreeItem.All(_library.Games);
            AllList.ItemsSource = new[] { _allItem };
            _treeItems = _library.Forest.Build(_library.Games);
            NodeTree.ItemsSource = _treeItems;

            var selected = AllTreeItems().FirstOrDefault(i => i.Key == _selectedKey);
            if (selected != null)
            {
                _selected = selected;
                selected.IsSelected = true;
                AllList.SelectedItem = null;
            }
            else
            {
                _selected = _allItem;
                _selectedKey = _allItem.Key;
                AllList.SelectedItem = _allItem;
            }
            NoNodesText.Visibility = _library.Forest.Trees.All(t => t.Children.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _updatingFilters = false;
        }
    }

    /// <summary>「すべてのゲーム」か木そのものを選んでいるか（どちらも絞り込まない）</summary>
    bool ShowsAllGames => _selected == _allItem || _selected.IsTree;

    IEnumerable<TreeItem> AllTreeItems() => _treeItems.SelectMany(i => i.SelfAndDescendants());

    TreeItem? FindItem(FilterSet node) => AllTreeItems().FirstOrDefault(i => i.Node == node);

    /// <summary>「ソロ限定 › ホラー」のような、選択中の項目までの道筋（木の名前は含めない）</summary>
    string PathOf(TreeItem target)
    {
        List<string>? Walk(IEnumerable<TreeItem> items)
        {
            foreach (var item in items)
            {
                if (item == target) return [item.Label];
                if (Walk(item.Children) is { } rest) return [item.Label, .. rest];
            }
            return null;
        }
        return string.Join(" › ", Walk(_treeItems.SelectMany(t => t.Children)) ?? [target.Label]);
    }

    void UpdateHeader()
    {
        TitleText.Text = _selected == _allItem ? _allItem.Label : PathOf(_selected);
        var count = _view.Cast<object>().Count();
        CountText.Text = $"{count} 本";
        EmptyState.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _library.Games.Count == 0
            ? _plugins.Scanners.Any()
                ? "まだゲームがありません。\n「再スキャン」でインストール済みのゲームを検出するか、\n実行ファイルやショートカットをここにドラッグ＆ドロップして追加してください。"
                : "まだゲームがありません。\n実行ファイルやショートカットをここにドラッグ＆ドロップして追加してください。\nSteam などのゲームは、プラグインを追加すると自動で見つかります。"
            : "条件に一致するゲームはありません。";
        EmptyPluginsButton.Visibility = _library.Games.Count == 0 && !_plugins.Scanners.Any() ? Visibility.Visible : Visibility.Collapsed;
    }

    void SelectFilter(TreeItem item)
    {
        _selected = item;
        _selectedKey = item.Key;
        OnQuickFilterChanged();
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

    /// <summary>フィルターセットの作成・編集画面を開く</summary>
    /// <param name="node">編集するフィルターセット。新規なら null</param>
    /// <param name="parent">親のフィルターセット（「その他」の場合もある）。第 1 層なら木（まだ一覧に無い木なら、保存時に足す）</param>
    /// <param name="draft">新規作成時の初期値</param>
    /// <param name="insertAt">新規作成時に兄弟の中で置く位置（省略時は最後）</param>
    void OpenNodeEditor(FilterSet? node, FilterSet parent, FilterSet? draft = null, int? insertAt = null)
    {
        var trees = _library.Forest.Trees;
        var siblings = parent.Children;
        var isRoot = _library.Forest.ParentOf(parent) == null && _library.Forest.OwnerOfOther(parent) == null;
        var candidates = isRoot ? _library.Games.ToList() : FindItem(parent)?.Games.ToList() ?? [];
        var position = node != null ? siblings.IndexOf(node) : Math.Clamp(insertAt ?? siblings.Count, 0, siblings.Count);

        // 親に当てはまるゲームのうち、この条件にも当てはまるもの（兄弟との重複は許す）
        IReadOnlyList<Game> Preview(FilterSet draftNode) => candidates
            .Where(g => isRoot ? draftNode.Matches(g) : draftNode.MatchesConditions(g))
            .ToList();

        var dialog = new FilterSetEditorWindow(node, _library, Preview, draft) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result == null) return;

        if (node == null) siblings.Insert(position, dialog.Result);
        if (isRoot && !trees.Contains(parent)) trees.Add(parent);
        parent.IsExpanded = true;
        _library.SaveForest();
        if (draft != null) _chips.Clear(); // 絞り込みを保存したので、チップは片付ける
        _selectedKey = "node:" + dialog.Result.Id; // 作成・編集したフィルターセットを表示する
        RefreshAll();
        OnQuickFilterChanged();
    }

    // ---- その場の絞り込み ----

    void OpenQuickPicker()
    {
        _pickerItems = _library.AllTags().Select(tag => new TagPickerItem(tag)).ToList();
        RefreshPickerItems();
        _pickerItems = _pickerItems
            .OrderBy(i => i.Tag.Kind)
            .ThenByDescending(i => i.Count)
            .ThenBy(i => i.Tag.Name, StringComparer.CurrentCulture)
            .ToList();
        QuickPicker.SetItems(_pickerItems);
        QuickPicker.FocusSearch();
        FilterPopup.IsOpen = true;
    }

    /// <summary>パネルの各タグの状態と「選んだら残る本数」を更新する</summary>
    void RefreshPickerItems()
    {
        var candidates = _library.Games.Where(MatchesSearch).ToList();
        foreach (var item in _pickerItems)
        {
            item.State = _chips.FirstOrDefault(c => c.Tag == item.Tag)?.State ?? TagPickState.None;
            var hypothetical = _chips.Where(c => c.Tag != item.Tag)
                .Append(new TagPickerItem(item.Tag) { State = TagPickState.Included })
                .ToList();
            item.Count = candidates.Count(g => MatchesFilters(g, hypothetical));
        }
    }

    void OnQuickFilterChanged()
    {
        if (FilterPopup.IsOpen) RefreshPickerItems();
        var active = _chips.Count > 0;
        QuickActions.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        // 「すべてのゲーム」や木そのものでは第 1 層に作るしかないので、ボタンを 1 つにする
        var onAll = ShowsAllGames;
        SaveSiblingButton.Visibility = onAll ? Visibility.Collapsed : Visibility.Visible;
        SaveChildButton.Content = onAll ? "フィルターセットを保存" : "↳ 下の階層に保存";
        QuickHint.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        _view.Refresh();
        UpdateHeader();
    }

    void QuickPicker_ItemInvoked(TagPickerItem item, bool secondary)
    {
        var target = secondary ? TagPickState.Excluded : TagPickState.Included;
        var chip = _chips.FirstOrDefault(c => c.Tag == item.Tag);
        if (chip == null) _chips.Add(new TagPickerItem(item.Tag) { State = target });
        else if (chip.State == target) _chips.Remove(chip);
        else chip.State = target;
        OnQuickFilterChanged();
    }

    void FilterButton_Click(object sender, RoutedEventArgs e)
    {
        // パネルの外（このボタン）をクリックして閉じた直後に、また開いてしまうのを防ぐ
        if ((DateTime.Now - _popupClosedAt).TotalMilliseconds < 300) return;
        OpenQuickPicker();
    }

    void FilterPopup_Closed(object? sender, EventArgs e) => _popupClosedAt = DateTime.Now;

    void Chip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TagPickerItem chip) return;
        chip.State = chip.State == TagPickState.Included ? TagPickState.Excluded : TagPickState.Included;
        OnQuickFilterChanged();
    }

    void RemoveChip_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TagPickerItem chip) _chips.Remove(chip);
        OnQuickFilterChanged();
    }

    void ClearQuickFilter_Click(object sender, RoutedEventArgs e)
    {
        _chips.Clear();
        OnQuickFilterChanged();
    }

    string ChipsName() =>
        string.Join("・", _chips.Select(c => (c.State == TagPickState.Excluded ? "非" : "") + c.Tag.Name));

    /// <summary>↳ 下の階層に保存：選択中のフィルターセット（または「その他」）の子として作る</summary>
    void SaveAsChild_Click(object sender, RoutedEventArgs e)
    {
        // 親の条件は木の階層で効くので、絞り込みの条件だけを引き継げばよい。
        void SaveTo(FilterSet parent) => OpenNodeEditor(null, parent,
            new FilterSet { Name = ChipsName(), MatchAll = true, Conditions = QuickFilter(_chips).Conditions });

        var trees = _library.Forest.Trees;
        if (_selected.Node is { } selected) SaveTo(selected);
        else if (trees.Count == 0) SaveTo(new FilterSet { Name = _library.Forest.NextTreeName() });
        else if (trees.Count == 1) SaveTo(trees[0]);
        else
        {
            // 「すべてのゲーム」からは、どの木に作るかを選んでもらう
            var menu = new ContextMenu { PlacementTarget = SaveChildButton, Placement = PlacementMode.Bottom };
            foreach (var tree in trees)
            {
                // 文字列のままだと「_」がアクセスキーとして消えるので、TextBlock で渡す
                var item = new MenuItem { Header = new TextBlock { Text = $"「{tree.Name}」に保存" } };
                item.Click += (_, _) => SaveTo(tree);
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }
    }

    /// <summary>⇉ 同じ階層に保存：選択中の条件に絞り込みを足して、兄弟のフィルターセットにする</summary>
    void SaveAsSibling_Click(object sender, RoutedEventArgs e)
    {
        if (_selected.Node is not { } selected) return;
        var chips = QuickFilter(_chips).Conditions;
        var forest = _library.Forest;

        if (_selected.IsOther)
        {
            // 「その他」は条件を持たないので、絞り込みの条件だけで、その階層の最後（「その他」の直前）に置く
            var owner = forest.OwnerOfOther(selected)!;
            OpenNodeEditor(null, owner, new FilterSet { Name = ChipsName(), MatchAll = true, Conditions = chips });
            return;
        }

        // 元の条件に絞り込みの条件を足し、元のフィルターセットのすぐ下に置く。元のフィルターセットの中身は変わらない。
        var parent = forest.ParentOf(selected)!;
        var siblings = forest.ListContaining(selected)!;
        OpenNodeEditor(null, parent,
            new FilterSet { Name = $"{selected.Name}・{ChipsName()}", MatchAll = true, Conditions = selected.ConditionsAndAlso(chips) },
            insertAt: siblings.IndexOf(selected) + 1);
    }

    // ---- イベント ----

    static Game? GameOf(object sender) => (sender as FrameworkElement)?.DataContext as Game;

    static TreeItem? TreeItemOf(object sender) => (sender as FrameworkElement)?.DataContext as TreeItem;

    void AllList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingFilters || AllList.SelectedItem is not TreeItem item) return;
        _updatingFilters = true;
        if (NodeTree.SelectedItem is TreeItem selected) selected.IsSelected = false;
        _updatingFilters = false;
        SelectFilter(item);
    }

    void NodeTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_updatingFilters || NodeTree.SelectedItem is not TreeItem item) return;
        _updatingFilters = true;
        AllList.SelectedItem = null;
        _updatingFilters = false;
        SelectFilter(item);
    }

    void EditNode_Click(object sender, RoutedEventArgs e)
    {
        if (TreeItemOf(sender)?.Node is { } node && _library.Forest.ParentOf(node) is { } parent) OpenNodeEditor(node, parent);
    }

    /// <summary>見出しの ＋：別の切り口で始める木を作る</summary>
    void AddTree_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TextInputWindow("ツリーを追加",
            "「ジャンル別」のように、別の切り口で始めるツリーの名前です。作ったあと、ツリーの ＋ でフィルターセットを追加します。",
            _library.Forest.NextTreeName()) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        var tree = new FilterSet { Name = dialog.Value };
        _library.Forest.Trees.Add(tree);
        _library.SaveForest();
        _selectedKey = "node:" + tree.Id;
        RefreshAll();
        OnQuickFilterChanged();
    }

    /// <summary>各行の ＋：その木・フィルターセット・「その他」の中に作る</summary>
    void AddChild_Click(object sender, RoutedEventArgs e)
    {
        if (TreeItemOf(sender)?.Node is { } parent) OpenNodeEditor(null, parent);
    }

    void MoveNodeUp_Click(object sender, RoutedEventArgs e) => MoveNode(sender, -1);

    void MoveNodeDown_Click(object sender, RoutedEventArgs e) => MoveNode(sender, +1);

    /// <summary>同じ階層の中で表示順を変える（中身には影響しない）</summary>
    void MoveNode(object sender, int offset)
    {
        if (TreeItemOf(sender)?.Node is not { } node || _library.Forest.ListContaining(node) is not { } list) return;
        MoveNodeTo(list, node, list.IndexOf(node) + offset);
    }

    void MoveNodeTo(List<FilterSet> list, FilterSet node, int target)
    {
        if (target < 0 || target >= list.Count || target == list.IndexOf(node)) return;
        list.Remove(node);
        list.Insert(target, node);
        _library.SaveForest();
        RefreshAll();
    }

    // ---- フィルターセットのドラッグでの並べ替え（同じ階層の中だけ） ----

    void NodeTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressedNode = null;
        // 開閉の矢印や ＋ を押したときはドラッグを始めない
        if (e.OriginalSource is not FrameworkElement source || IsInButton(source)) return;
        if (ItemsControl.ContainerFromElement(null, source) is TreeViewItem { DataContext: TreeItem { IsOther: false, Node: { } node } })
        {
            _pressedNode = node;
            _pressedAt = e.GetPosition(NodeTree);
        }
    }

    static bool IsInButton(DependencyObject? element)
    {
        // 文字（Run など）は VisualTreeHelper でたどれないので、論理ツリーで親を探す
        for (; element is not null and not TreeViewItem;
             element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
            if (element is ButtonBase) return true;
        return false;
    }

    void NodeTree_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedNode is not { } node) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _pressedNode = null;
            return;
        }
        var moved = e.GetPosition(NodeTree) - _pressedAt;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        _pressedNode = null;
        _draggedNode = node;
        var container = FindContainer(NodeTree, node);
        if (container != null) container.Opacity = 0.5;
        try
        {
            // 運ぶフィルターセットは _draggedNode で持つ。データは、他のアプリに受け取られない独自形式の目印だけにする
            DragDrop.DoDragDrop(NodeTree, new DataObject("GameCont.Node", node.Id), DragDropEffects.Move);
        }
        finally
        {
            _draggedNode = null;
            DropLine.Visibility = Visibility.Collapsed;
            container?.ClearValue(OpacityProperty);
        }
    }

    void NodeTree_DragOver(object sender, DragEventArgs e)
    {
        if (_draggedNode is not { } node) return; // ファイルのドロップはウィンドウ側で扱う
        e.Handled = true;
        ScrollWhileDragging(e.GetPosition(NodeTree).Y);

        var drop = FindDropPosition(node, e.GetPosition(NodeTree).Y);
        e.Effects = drop != null ? DragDropEffects.Move : DragDropEffects.None;
        DropLine.Visibility = drop is { Moves: true } ? Visibility.Visible : Visibility.Collapsed;
        if (drop != null) DropLine.Margin = new Thickness(drop.Line.X + 10, Math.Max(0, drop.Line.Y - 1), 12, 0);
    }

    void NodeTree_DragLeave(object sender, DragEventArgs e) => DropLine.Visibility = Visibility.Collapsed;

    void NodeTree_Drop(object sender, DragEventArgs e)
    {
        if (_draggedNode is not { } node) return;
        e.Handled = true;
        if (FindDropPosition(node, e.GetPosition(NodeTree).Y) is { Moves: true } drop)
            MoveNodeTo(drop.List, node, drop.Target);
    }

    /// <param name="List">並べ替える階層の一覧</param>
    /// <param name="Target">移動後の位置</param>
    /// <param name="Moves">今の位置から動くか</param>
    /// <param name="Line">線を引く位置（NodeTree の座標）</param>
    sealed record DropPosition(List<FilterSet> List, int Target, bool Moves, Point Line);

    /// <summary>マウスの高さから、同じ階層のどこに入るかを求める。階層の範囲の外なら null</summary>
    DropPosition? FindDropPosition(FilterSet node, double y)
    {
        if (_library.Forest.ListContaining(node) is not { } list) return null;
        var parent = _library.Forest.ParentOf(node);
        ItemsControl? level = parent == null ? NodeTree : FindContainer(NodeTree, parent);
        if (level == null) return null;

        // 並びは一覧と同じで、木の一覧以外は最後に「その他」が付く。高さには開いている子も含む
        var rows = new List<(Point Top, double Bottom)>();
        foreach (var item in level.Items)
        {
            if (level.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem row) return null;
            var top = row.TranslatePoint(new Point(), NodeTree);
            rows.Add((top, top.Y + row.ActualHeight));
        }
        if (rows.Count != list.Count + (parent == null ? 0 : 1)) return null;
        // 木の並べ替えでは、木の下の余白も「最後へ」とみなす
        if (parent != null && (y < rows[0].Top.Y || y > rows[^1].Bottom)) return null;

        // 「その他」より下には置けない
        var gap = 0;
        while (gap < list.Count && y >= (rows[gap].Top.Y + rows[gap].Bottom) / 2) gap++;

        var index = list.IndexOf(node);
        var target = gap > index ? gap - 1 : gap; // 自分が抜けた分だけ詰まる
        return new DropPosition(list, target, target != index,
            gap < rows.Count ? rows[gap].Top : new Point(rows[^1].Top.X, rows[^1].Bottom));
    }

    static TreeViewItem? FindContainer(ItemsControl parent, FilterSet node)
    {
        foreach (var item in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container) continue;
            if (item is TreeItem treeItem && treeItem.Node == node) return container;
            if (FindContainer(container, node) is { } found) return found;
        }
        return null;
    }

    /// <summary>ドラッグしたまま木の上端・下端に近づいたら、その方向へスクロールする</summary>
    void ScrollWhileDragging(double y)
    {
        const double edge = 24;
        if (y >= edge && y <= NodeTree.ActualHeight - edge) return;
        if (FindScrollViewer(NodeTree) is not { } viewer) return;
        if (y < edge) viewer.LineUp();
        else viewer.LineDown();
        viewer.UpdateLayout(); // 線の位置をスクロール後に合わせる
    }

    static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer viewer) return viewer;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }

    void DeleteNode_Click(object sender, RoutedEventArgs e)
    {
        if (TreeItemOf(sender)?.Node is not { } node || _library.Forest.ListContaining(node) is not { } list) return;
        var children = node.Children.Count > 0 ? $"\n子のフィルターセット（{node.Children.Count} 個）もまとめて削除されます。" : "";
        var answer = MessageBox.Show(this, $"{(_library.Forest.Trees.Contains(node) ? "ツリー" : "フィルターセット")}「{node.Name}」を削除しますか？{children}\n（ゲームやタグは削除されません）",
            "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        list.Remove(node);
        _library.SaveForest();
        RefreshAll();
        OnQuickFilterChanged();
    }

    void RenameTree_Click(object sender, RoutedEventArgs e)
    {
        if (TreeItemOf(sender) is not { IsTree: true, Node: { } tree }) return;
        var dialog = new TextInputWindow("ツリーの名前を変更", "サイドバーに表示する名前です。", tree.Name) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        tree.Name = dialog.Value;
        _library.SaveForest();
        RefreshAll();
    }

    void RenameOther_Click(object sender, RoutedEventArgs e)
    {
        if (TreeItemOf(sender) is not { IsOther: true, Node: { } other } item) return;
        var dialog = new TextInputWindow("「その他」の名前を変更",
            "どのフィルターセットにも当てはまらないゲームを入れる項目の名前です。", item.Label) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        other.Name = dialog.Value;
        _library.SaveForest();
        RefreshAll();
        UpdateHeader();
    }

    void TagManager_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TagManagerWindow(_library) { Owner = this };
        dialog.ShowDialog();
        if (!dialog.Changed) return;
        RefreshAll();
        OnQuickFilterChanged();
    }

    void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_view is null) return;
        OnQuickFilterChanged();
    }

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
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocused)
        {
            SearchBox.Clear();
            e.Handled = true;
        }
        else if (e.Key == Key.F5 && RescanButton.IsEnabled)
        {
            e.Handled = true;
            await RescanAsync();
            await FetchTagsAsync();
        }
    }
}
