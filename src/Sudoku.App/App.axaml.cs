using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Sudoku.App.Themes;

namespace Sudoku.App;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow
            {
                DataContext = new GameViewModel(new GameStore(GameStore.DefaultFile), new PlayStore(Path.GetDirectoryName(GameStore.DefaultFile)!), new ThemeManager(this, ThemeManager.DefaultFile)),
            };
        base.OnFrameworkInitializationCompleted();
    }
}
