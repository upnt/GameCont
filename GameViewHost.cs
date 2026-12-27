using System.ComponentModel;
using System.Windows.Input;
using GameCont.Models;
using GameCont.Plugins;
using GameCont.Services;

namespace GameCont;

/// <summary>ビューに渡す、アプリの機能</summary>
sealed class GameViewHost(string viewKey, AppSettings settings, ICollectionView games, Action<Game?> launch, Action<Game?> toggleFavorite) : IGameViewHost
{
    public ICollectionView Games => games;
    public ICommand LaunchCommand { get; } = new GameCommand(launch);
    public ICommand ToggleFavoriteCommand { get; } = new GameCommand(toggleFavorite);

    public string? GetSetting(string key) => settings.ViewSettings.GetValueOrDefault($"{viewKey}:{key}");

    public void SetSetting(string key, string value)
    {
        settings.ViewSettings[$"{viewKey}:{key}"] = value;
        LibraryStore.SaveSettings(settings);
    }

    sealed class GameCommand(Action<Game?> action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } } // 常に実行できる
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => action(parameter as Game);
    }
}
