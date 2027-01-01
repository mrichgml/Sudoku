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
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}
