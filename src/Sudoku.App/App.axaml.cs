using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Sudoku.App.Themes;

namespace Sudoku.App;

public sealed class App : Application
{
    /// <summary>Tells this Sudoku when a newer one takes over. Null in tests.</summary>
    internal static OnlyGame? Only { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new GameViewModel(new GameStore(GameStore.DefaultFile), new PlayStore(Path.GetDirectoryName(GameStore.DefaultFile)!), new ThemeManager(this, ThemeManager.DefaultFile)),
            };
            if (Only is { } only)
                CloseWhenReplaced(only, desktop.MainWindow);
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Closing the window saves the game, as when the player closes it.</summary>
    private static async void CloseWhenReplaced(OnlyGame only, Window window)
    {
        await only.Replaced.ConfigureAwait(false);
        Dispatcher.UIThread.Post(window.Close);
    }
}
