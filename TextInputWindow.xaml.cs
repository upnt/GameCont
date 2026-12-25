using System.Windows;
using GameCont.Services;

namespace GameCont;

/// <summary>1 行の文字を入力してもらう小さなダイアログ</summary>
public partial class TextInputWindow : Window
{
    public string Value { get; private set; } = "";

    public TextInputWindow(string title, string message, string initialValue)
    {
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        Title = HeaderText.Text = title;
        MessageText.Text = message;
        InputBox.Text = initialValue;
        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        var value = InputBox.Text.Trim();
        if (value.Length == 0)
        {
            MessageBox.Show(this, "名前を入力してください。", "GameCont", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Value = value;
        DialogResult = true;
    }
}
