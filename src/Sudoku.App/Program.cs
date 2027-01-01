using Avalonia;
using Velopack;

namespace Sudoku.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // The installer starts the app briefly while installing and uninstalling. This answers it, and must come first.
        VelopackApp.Build().Run();
        // Before the saved game is read, so that it includes the last move from a window that was still open.
        using var only = OnlyGame.TakeOver(Path.GetDirectoryName(GameStore.DefaultFile)!, TimeSpan.FromSeconds(5));
        App.Only = only;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}
