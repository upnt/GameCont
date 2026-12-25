using System.Windows;
using GameCont.Models;
using GameCont.Services;

namespace GameCont;

/// <summary>タグの名前と種類を変える。既にあるタグと同じにすると統合になる</summary>
public partial class RenameTagWindow : Window
{
    static readonly TagKind[] SelectableKinds = TagInfo.EditableKinds;

    readonly Tag _from;
    readonly HashSet<Tag> _existing;

    public Tag? Result { get; private set; }

    public RenameTagWindow(Tag from, IEnumerable<Tag> existing)
    {
        _from = from;
        _existing = existing.ToHashSet();
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);

        FromText.Text = $"「{from.Display}」を、すべてのゲームで変更します。";
        KindBox.ItemsSource = SelectableKinds.Select(k => new { Kind = k, Label = TagInfo.KindLabel(k) }).ToList();
        KindBox.SelectedIndex = Math.Max(0, Array.IndexOf(SelectableKinds, from.Kind));
        NameBox.Text = from.Name;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    Tag? Target => NameBox.Text.Trim() is { Length: > 0 } name && KindBox.SelectedIndex >= 0
        ? new Tag(SelectableKinds[KindBox.SelectedIndex], name)
        : null;

    void Input_Changed(object sender, RoutedEventArgs e)
    {
        if (MergeNote == null) return;
        var target = Target;
        var merges = target != null && target != _from && _existing.Contains(target);
        MergeText.Text = merges ? $"既にある「{target!.Display}」に統合されます。" : "";
        MergeNote.Visibility = merges ? Visibility.Visible : Visibility.Collapsed;
        OkButton.Content = merges ? "統合" : "変更";
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (Target is not { } target)
        {
            MessageBox.Show(this, "名前を入力してください。", "GameCont", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Result = target;
        DialogResult = true;
    }
}
