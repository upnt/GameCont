using System.Windows;
using System.Windows.Controls;
using GameCont.Plugins;

namespace GameCont;

/// <summary>標準のビュー。大きな画像のカードを並べる</summary>
public partial class CardView : UserControl
{
    public CardView(IGameViewHost host)
    {
        InitializeComponent();
        DataContext = host;
    }
}

/// <summary>標準のビューも、プラグインのビューと同じ形で扱う</summary>
sealed class CardGameView : IGameView
{
    public string Id => "cards";
    public string Name => "カード";
    public string Glyph => "▭";
    public FrameworkElement Create(IGameViewHost host) => new CardView(host);
}
