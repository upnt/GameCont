using System.Windows;
using System.Windows.Input;
using GameCont.Models;
using GameCont.Services;
using GameCont.Services.Igdb;

namespace GameCont;

/// <summary>IGDB を名前で検索し、ゲームの照合先を手動で選ぶダイアログ</summary>
public partial class IgdbMatchWindow : Window
{
    readonly IgdbTagService _igdb;

    /// <summary>選んだゲームの情報（タグ取得済み）</summary>
    public IgdbInfo? Result { get; private set; }

    public IgdbMatchWindow(IgdbTagService igdb, string initialQuery)
    {
        _igdb = igdb;
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        QueryBox.Text = initialQuery;
        Loaded += async (_, _) => await SearchAsync();
    }

    async Task SearchAsync()
    {
        SearchButton.IsEnabled = false;
        StatusText.Text = "検索しています...";
        try
        {
            var candidates = await _igdb.SearchAsync(QueryBox.Text, 20);
            CandidateList.ItemsSource = candidates;
            StatusText.Text = candidates.Count == 0 ? "見つかりませんでした。" : $"{candidates.Count} 件の候補";
        }
        catch (Exception ex)
        {
            StatusText.Text = "検索できませんでした: " + ex.Message;
        }
        finally
        {
            SearchButton.IsEnabled = true;
        }
    }

    async Task ChooseAsync()
    {
        if (CandidateList.SelectedItem is not IgdbCandidate candidate) return;
        OkButton.IsEnabled = false;
        StatusText.Text = "タグを取得しています...";
        try
        {
            Result = await _igdb.FetchByIdAsync(candidate.Id, manualMatch: true);
            if (Result == null)
            {
                StatusText.Text = "このゲームの情報を取得できませんでした。";
                return;
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = "タグを取得できませんでした: " + ex.Message;
        }
        finally
        {
            OkButton.IsEnabled = CandidateList.SelectedItem != null;
        }
    }

    async void Search_Click(object sender, RoutedEventArgs e) => await SearchAsync();

    async void QueryBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true; // 既定ボタン（選択）ではなく検索を実行する
        await SearchAsync();
    }

    void CandidateList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) =>
        OkButton.IsEnabled = CandidateList.SelectedItem != null;

    async void CandidateList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await ChooseAsync();

    async void Ok_Click(object sender, RoutedEventArgs e) => await ChooseAsync();
}
