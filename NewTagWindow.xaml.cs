using System.Windows;
using GameCont.Models;
using GameCont.Services;

namespace GameCont;

/// <summary>種類と名前を決めて、新しいタグを作る</summary>
public partial class NewTagWindow : Window
{
    public Tag? Result { get; private set; }

    public NewTagWindow(TagKind kind, string name)
    {
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        KindBox.ItemsSource = TagInfo.EditableKinds.Select(k => new { Label = TagInfo.KindLabel(k) }).ToList();
        KindBox.SelectedIndex = Array.IndexOf(TagInfo.EditableKinds, kind);
        NameBox.Text = name;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "名前を入力してください。", "GameCont", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Result = new Tag(TagInfo.EditableKinds[KindBox.SelectedIndex], name);
        DialogResult = true;
    }
}
