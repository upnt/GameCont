using System.Diagnostics;
using System.Windows;
using GameCont.Models;
using GameCont.Plugins;
using GameCont.Services;
using Microsoft.Win32;

namespace GameCont;

public partial class EditGameWindow : Window
{
    static readonly string[] GenericProductNames = ["Unreal", "Unity", "Bootstrap", "Launcher"];

    readonly Game? _game;
    readonly LibraryService _library;
    readonly IMetadataProvider? _metadata; // 準備ができていないときは null
    IgdbInfo? _pendingIgdb;
    bool _igdbChanged;

    // 編集中のタグ（保存するまでゲームには反映しない）
    readonly List<Tag> _added;
    readonly List<Tag> _removed;
    bool _favorite;
    bool _hidden;
    List<TagPickerItem> _pickerItems = [];

    /// <summary>保存されたゲーム（新規追加時は新しいインスタンス）</summary>
    public Game? Result { get; private set; }

    public EditGameWindow(Game? game, string? presetPath, LibraryService library, IMetadataProvider? metadata)
    {
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        MaxHeight = SystemParameters.WorkArea.Height - 40;
        _game = game;
        _library = library;
        _metadata = metadata is { IsConfigured: true } ? metadata : null;
        _added = game?.AddedTags.ToList() ?? [];
        _removed = game?.RemovedTags.ToList() ?? [];
        _favorite = game?.IsFavorite ?? false;
        _hidden = game?.IsHidden ?? false;
        TagPickerControl.AllowCreate = true;
        TagPickerControl.Hint = "クリックで付ける / 外す。新しい名前を入力するか、種類の見出しの ＋ を押すと、新しいタグを作成できます。";
        TagPickerControl.ItemInvoked += TagPicker_ItemInvoked;
        TagPickerControl.CreateRequested += tag =>
        {
            AddTag(tag);
            if (TagPopup.IsOpen) LoadPickerItems(); // 作ったタグを一覧にも出す
        };
        PlayerCountBox.Text = game?.PlayerCount ?? "";
        PlatformBox.TextChanged += (_, _) => ShowTags();
        PlayerCountBox.TextChanged += (_, _) => ShowTags();

        if (game == null)
        {
            PlatformBox.Text = PlatformInfo.Other;
            if (presetPath != null) ApplyExecutable(presetPath);
        }
        else
        {
            Title = HeaderText.Text = "ゲームを編集";
            NameBox.Text = game.DisplayName;
            PlatformBox.Text = game.Platform;
            ExeBox.Text = game.ExecutablePath ?? "";
            ArgsBox.Text = game.Arguments ?? "";
            UriBox.Text = game.LaunchUri ?? "";
            CoverBox.Text = game.CustomCover ?? "";

            if (!game.IsManual)
            {
                NoteText.Text = $"{game.Platform} から自動検出されたゲームです。表示名、カバー画像、タグを変更できます。";
                PlatformBox.IsEnabled = ExeBox.IsEnabled = ArgsBox.IsEnabled = UriBox.IsEnabled = BrowseExeButton.IsEnabled = false;
            }
        }
        if (string.IsNullOrEmpty(NoteText.Text)) NoteText.Visibility = Visibility.Collapsed;
        ShowTags();

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    void ApplyExecutable(string path)
    {
        ExeBox.Text = path;
        if (string.IsNullOrWhiteSpace(NameBox.Text)) NameBox.Text = GuessName(path);
    }

    static string GuessName(string path)
    {
        if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var product = FileVersionInfo.GetVersionInfo(path).ProductName?.Trim();
                if (!string.IsNullOrEmpty(product)
                    && !GenericProductNames.Any(w => product.Contains(w, StringComparison.OrdinalIgnoreCase)))
                    return product;
            }
            catch
            {
                // バージョン情報が無ければファイル名を使う
            }
        }
        return Path.GetFileNameWithoutExtension(path);
    }

    void BrowseExe_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "ゲームの実行ファイルを選択",
            Filter = "実行ファイル・ショートカット (*.exe;*.lnk;*.url;*.bat)|*.exe;*.lnk;*.url;*.bat|すべてのファイル (*.*)|*.*",
            DereferenceLinks = false,
        };
        if (dialog.ShowDialog(this) == true) ApplyExecutable(dialog.FileName);
    }

    void BrowseCover_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "カバー画像を選択",
            Filter = "画像 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|すべてのファイル (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) == true) CoverBox.Text = dialog.FileName;
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            Warn("名前を入力してください。");
            return;
        }
        var cover = NullIfEmpty(CoverBox.Text);
        if (cover != null && !CoverConverter.TryGetAllowedUri(cover, out _))
        {
            Warn("カバー画像には https の URL か、この PC 上にある画像ファイルを指定してください。\n（http の URL やネットワーク上の共有フォルダーは使えません）");
            return;
        }

        if (IsPlayerCountInvalid)
        {
            Warn("遊べる人数を読み取れません。「1,4」「2-4」「8+」のように入力してください。\n（分からないときは空欄にします）");
            return;
        }

        if (_game is { IsManual: false })
        {
            _game.CustomName = name == _game.Name ? null : name;
            _game.CustomCover = cover;
            ApplyTags(_game);
            Result = _game;
            DialogResult = true;
            return;
        }

        var exe = NullIfEmpty(ExeBox.Text.Trim().Trim('"'));
        var uri = NullIfEmpty(UriBox.Text);
        if (exe == null && uri == null)
        {
            Warn("実行ファイルか起動 URI のどちらかを指定してください。");
            return;
        }
        if (exe != null && !File.Exists(exe)
            && MessageBox.Show(this, "指定された実行ファイルが見つかりません。このまま保存しますか？", "GameCont",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var game = _game ?? new Game { Id = "manual:" + Guid.NewGuid().ToString("N"), IsManual = true };
        game.Name = name;
        game.CustomName = null;
        game.Platform = NullIfEmpty(PlatformBox.Text) ?? PlatformInfo.Other;
        game.ExecutablePath = exe;
        game.Arguments = NullIfEmpty(ArgsBox.Text);
        game.LaunchUri = uri;
        game.InstallPath = exe != null ? Path.GetDirectoryName(exe) : null;
        game.CustomCover = cover;
        ApplyTags(game);
        Result = game;
        DialogResult = true;
    }

    void ApplyTags(Game game)
    {
        game.AddedTags = _added.ToList();
        game.RemovedTags = _removed.ToList();
        game.IsFavorite = _favorite;
        game.IsHidden = _hidden;
        game.PlayerCount = EnteredPlayerCount;
        if (_igdbChanged) game.Igdb = _pendingIgdb;
    }

    // ---- タグの編集 ----

    IgdbInfo? CurrentIgdb => _igdbChanged ? _pendingIgdb : _game?.Igdb;

    string CurrentPlatform => _game is { IsManual: false } ? _game.Platform : NullIfEmpty(PlatformBox.Text) ?? PlatformInfo.Other;

    /// <summary>入力された遊べる人数を、保存する書式にそろえたもの。空欄や読み取れないものは null</summary>
    string? EnteredPlayerCount => PlayerCounts.Parse(PlayerCountBox.Text) is { } ranges ? PlayerCounts.Format(ranges) : null;

    bool IsPlayerCountInvalid => !string.IsNullOrWhiteSpace(PlayerCountBox.Text) && EnteredPlayerCount == null;

    bool IsManualGame => _game?.IsManual ?? true;

    /// <summary>編集中の値で、実際に付くタグを計算する</summary>
    List<Tag> EffectiveTags() =>
        Game.ComputeTags(CurrentPlatform, CurrentIgdb, EnteredPlayerCount, _added, _removed, _favorite, _hidden, IsManualGame).ToList();

    List<Tag> CurrentAutoTags() => Game.AutoTags(CurrentPlatform, CurrentIgdb, EnteredPlayerCount).ToList();

    void ShowTags()
    {
        var info = CurrentIgdb;
        IgdbText.Text = info switch
        {
            null when _metadata == null => "「プラグイン」から IGDB を追加して設定すると使えます",
            null => _game == null ? "保存後に自動で照合します" : "まだ照合していません",
            { GameId: null } => "IGDB で見つかりませんでした",
            _ => $"{info.MatchedName}{(info.IsManualMatch ? "（手動で選択）" : "")}",
        };
        IgdbButton.IsEnabled = _metadata != null;

        // 人数のタグは数が多いので、チップには並べず、人数の欄の横にまとめて出す
        var effective = EffectiveTags();
        var source = EnteredPlayerCount == null && info?.MaxPlayers is { } max ? $"IGDB: 最大 {max} 人　" : "";
        PlayerCountText.Text = IsPlayerCountInvalid ? "読み取れません（例: 1,4 / 2-4 / 8+）" : source + string.Join("・", effective.Where(t => t.Kind == TagKind.PlayerCount).Select(t => t.Name));

        var auto = CurrentAutoTags();
        var added = _added.Select(_library.Rules.Resolve).ToHashSet();
        TagChips.ItemsSource = effective.Where(t => t.Kind != TagKind.PlayerCount).Select(tag => new TagChipVM(tag,
            isUserAdded: added.Contains(tag) && !auto.Contains(tag),
            sourceLabel: tag.Kind == TagKind.Status ? "状態" : added.Contains(tag) && !auto.Contains(tag) ? "自分で足したタグ" : "自動で付いたタグ",
            canRemove: tag != TagInfo.ManuallyAdded)).ToList();

        // 外したタグのうち、今も自動で付く対象のもの（取り込み直しても付かない）を「戻す」候補として出す
        var removed = _removed.Where(auto.Contains).ToList();
        RemovedChips.ItemsSource = removed;
        RemovedPanel.Visibility = removed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (TagPopup.IsOpen) RefreshPickerStates();
    }

    void AddTag(Tag tag)
    {
        tag = _library.Rules.Resolve(tag);
        if (tag == TagInfo.Favorite) _favorite = true;
        else if (tag == TagInfo.Hidden) _hidden = true;
        else if (_removed.Remove(tag) && CurrentAutoTags().Contains(tag)) { } // 外していた自動のタグを戻した
        else if (!EffectiveTags().Contains(tag)) _added.Add(tag);
        ShowTags();
    }

    void RemoveTag(Tag tag)
    {
        if (tag == TagInfo.Favorite) _favorite = false;
        else if (tag == TagInfo.Hidden) _hidden = false;
        else
        {
            _added.RemoveAll(t => _library.Rules.Resolve(t) == tag);
            // 自動で付くタグは「外したタグ」として記録し、取り直しても付かないようにする
            if (CurrentAutoTags().Contains(tag) && !_removed.Contains(tag)) _removed.Add(tag);
        }
        ShowTags();
    }

    void OpenTagPicker()
    {
        LoadPickerItems();
        TagPickerControl.FocusSearch();
        TagPopup.IsOpen = true;
    }

    void LoadPickerItems()
    {
        var vocabulary = _library.AllTags().Union(_library.ConditionTags()).Union(EffectiveTags()).Union(_removed).Distinct()
            .Where(t => t.Kind != TagKind.PlayerCount) // 人数の欄で決める
            .ToList();
        _pickerItems = vocabulary
            .Select(tag => new TagPickerItem(tag) { Count = _library.Games.Count(g => g.GetTags().Contains(tag)) })
            .OrderBy(i => i.Tag.Kind)
            .ThenByDescending(i => i.Count)
            .ThenBy(i => i.Tag.Name, StringComparer.CurrentCulture)
            .ToList();
        RefreshPickerStates();
        TagPickerControl.SetItems(_pickerItems);
    }

    void RefreshPickerStates()
    {
        var effective = EffectiveTags().ToHashSet();
        foreach (var item in _pickerItems)
            item.State = effective.Contains(item.Tag) ? TagPickState.Included : TagPickState.None;
    }

    void TagPicker_ItemInvoked(TagPickerItem item, bool secondary)
    {
        if (item.State == TagPickState.Included) RemoveTag(item.Tag);
        else AddTag(item.Tag);
    }

    void AddTag_Click(object sender, RoutedEventArgs e) => OpenTagPicker();

    void RemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TagChipVM { CanRemove: true } chip) RemoveTag(chip.Tag);
    }

    void RestoreTag_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is Tag tag) AddTag(tag);
    }

    /// <summary>このゲームでだけ、タグを別の名前のタグに付け替える（種類はそのまま）</summary>
    void RenameTagForGame_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TagChipVM { CanRename: true } chip) return;
        var dialog = new TextInputWindow("このゲームでだけ名前を変える",
            $"このゲームの「{chip.Tag.Name}」を、別の名前のタグに付け替えます。ほかのゲームには影響しません。" +
            "すべてのゲームで変えるときは「タグ管理」を使います。", chip.Tag.Name) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Value == chip.Tag.Name) return;
        RemoveTag(chip.Tag);
        AddTag(new Tag(chip.Tag.Kind, dialog.Value));
    }

    void ChooseIgdb_Click(object sender, RoutedEventArgs e)
    {
        if (_metadata == null) return;
        var query = string.IsNullOrWhiteSpace(_game?.Name) ? NameBox.Text : _game.Name;
        if (_metadata.ChooseMatch(this, query) is not { } chosen) return;
        _pendingIgdb = chosen;
        _igdbChanged = true;
        ShowTags();
    }

    void Warn(string message) =>
        MessageBox.Show(this, message, "GameCont", MessageBoxButton.OK, MessageBoxImage.Warning);

    static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
