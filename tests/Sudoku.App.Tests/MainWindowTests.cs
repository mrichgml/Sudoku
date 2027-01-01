using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sudoku.App.Tests;
using Sudoku.App.Themes;
using Sudoku.Engine;
using Sudoku.Engine.Generation;
using Sudoku.Engine.Play;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace Sudoku.App.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Plays the game through the real window, with simulated keys and clicks.</summary>
public sealed class MainWindowTests : IDisposable
{
    private static readonly Puzzle Puzzle = PuzzleGenerator.Generate(GameType.Classic, Level.Medium, 7);
    private readonly string _folder = Directory.CreateTempSubdirectory("sudoku-test").FullName;

    private string SaveFile => Path.Combine(_folder, "nested", "game.json");

    private string SettingsFile => Path.Combine(_folder, "nested", "settings.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private (MainWindow Window, GameViewModel Model) Open(Game? saved = null)
    {
        var store = new GameStore(SaveFile);
        if (saved is not null)
            Assert.True(store.Save(saved));
        var themes = new ThemeManager(Application.Current!, SettingsFile);
        if (themes.Animations)
            themes.SetAnimations(false); // Pictures must not catch a fade half way.
        var model = new GameViewModel(store, themes);
        var window = new MainWindow { DataContext = model };
        window.Show();
        return (window, model);
    }

    private static void Press(MainWindow window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
    }

    private static void Click(MainWindow window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static void ClickCell(MainWindow window, int cell)
    {
        var board = window.GetVisualDescendants().OfType<BoardView>().Single();
        Click(window, board.TranslatePoint(board.CellBounds(cell).Center, window)!.Value);
    }

    private static void ClickButton(MainWindow window, Func<Button, bool> which)
    {
        Dispatcher.UIThread.RunJobs();
        var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && which(b));
        Click(window, button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value);
    }

    /// <summary>Saves a picture when SUDOKU_SCREENSHOTS names a folder, so the design can be looked at.</summary>
    private static void Screenshot(MainWindow window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("SUDOKU_SCREENSHOTS") is { Length: > 0 } folder)
            frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
    }

    private static int FirstEmpty => Puzzle.Givens.ToList().IndexOf(0);

    [AvaloniaFact]
    public async Task First_run_offers_levels_and_starts_a_game()
    {
        var (window, model) = Open();
        Assert.True(model.IsChoosing);
        Screenshot(window, "new-game");

        ClickButton(window, b => b.Content is Level.Hard);
        for (var i = 0; i < 500 && model.Game is null; i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Equal(Level.Hard, model.Game!.Puzzle.Level);
        Assert.True(model.IsPlaying);
        Assert.True(File.Exists(SaveFile));
        window.Close();
    }

    [AvaloniaFact]
    public void Keyboard_moves_enters_notes_and_undoes()
    {
        var (window, model) = Open(new Game(Puzzle));
        model.SelectedCell = 0;
        Press(window, PhysicalKey.ArrowLeft);
        Assert.Equal(8, model.SelectedCell);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal(17, model.SelectedCell);

        model.SelectedCell = FirstEmpty;
        Press(window, PhysicalKey.N);
        Press(window, PhysicalKey.Digit3);
        Assert.True(model.Game!.HasNote(FirstEmpty, 3));
        Press(window, PhysicalKey.N);
        Press(window, PhysicalKey.NumPad5);
        Assert.Equal(5, model.Game.Values[FirstEmpty]);
        Press(window, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.True(model.Game.HasNote(FirstEmpty, 3));
        Press(window, PhysicalKey.Y, RawInputModifiers.Control);
        Assert.Equal(5, model.Game.Values[FirstEmpty]);
        Press(window, PhysicalKey.Delete);
        Assert.Equal(0, model.Game.Values[FirstEmpty]);
        window.Close();
    }

    [AvaloniaFact]
    public void Mouse_selects_cells_and_uses_the_number_pad()
    {
        var (window, model) = Open(new Game(Puzzle));
        var last = Puzzle.Givens.ToList().LastIndexOf(0);
        ClickCell(window, last);
        Assert.Equal(last, model.SelectedCell);
        ClickButton(window, b => b.CommandParameter is 6);
        Assert.Equal(6, model.Game!.Values[last]);

        // The keyboard must still work after a button was clicked.
        ClickButton(window, b => b.Content is "Undo");
        Assert.Equal(0, model.Game.Values[last]);
        Press(window, PhysicalKey.Digit2);
        Assert.Equal(2, model.Game.Values[last]);
        window.Close();
    }

    [AvaloniaFact]
    public void Closing_and_reopening_resumes_the_game()
    {
        var (window, model) = Open(new Game(Puzzle) { Elapsed = TimeSpan.FromSeconds(125) });
        model.SelectedCell = FirstEmpty;
        Press(window, PhysicalKey.Digit4);
        window.Close();

        var (again, resumed) = Open();
        Assert.False(resumed.IsChoosing);
        Assert.Equal(4, resumed.Game!.Values[FirstEmpty]);
        Assert.StartsWith("2:0", resumed.TimeText, StringComparison.Ordinal);
        Press(again, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.Equal(0, resumed.Game.Values[FirstEmpty]);
        again.Close();
    }

    [AvaloniaFact]
    public void Pausing_hides_the_board_and_blocks_moves()
    {
        var (window, model) = Open(new Game(Puzzle));
        model.SelectedCell = FirstEmpty;
        Press(window, PhysicalKey.P);
        Assert.True(model.IsBoardHidden);
        Press(window, PhysicalKey.Digit4);
        Assert.Equal(0, model.Game!.Values[FirstEmpty]);
        Screenshot(window, "paused");
        Press(window, PhysicalKey.P);
        Assert.True(model.IsPlaying);
        window.Close();
    }

    [AvaloniaFact]
    public void Escape_keeps_the_current_game()
    {
        var (window, model) = Open(new Game(Puzzle));
        ClickButton(window, b => b.Content is "New game");
        Assert.True(model.IsChoosing);
        Press(window, PhysicalKey.Escape);
        Assert.True(model.IsPlaying);
        window.Close();
    }

    [AvaloniaFact]
    public void Solving_shows_the_result()
    {
        var (window, model) = Open(new Game(Puzzle));
        for (var cell = 0; cell < 81; cell++)
            if (Puzzle.Givens[cell] == 0)
            {
                model.SelectedCell = cell;
                Press(window, PhysicalKey.Digit1 + Puzzle.Solution[cell] - 1);
            }
        Assert.True(model.IsSolved);
        Screenshot(window, "solved");
        window.Close();
        Assert.True(Open().Model.IsChoosing); // A finished game is not resumed.
    }

    [AvaloniaFact]
    public void A_damaged_save_is_set_aside()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SaveFile)!);
        File.WriteAllText(SaveFile, "damaged");
        Assert.True(Open().Model.IsChoosing);
        Assert.Equal("damaged", File.ReadAllText(SaveFile + ".unreadable"));
    }

    public static TheoryData<string, int, int> ThemesAndSizes()
    {
        var data = new TheoryData<string, int, int> { { "light", 720, 600 } };
        foreach (var theme in Theme.BuiltIn)
            data.Add(theme.Id, 980, 720);
        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ThemesAndSizes))]
    public void Window_is_drawn_in_each_theme(string theme, int width, int height)
    {
        var sample = new ThemesViewModel(new ThemeManager(Application.Current!, SettingsFile)).Sample;
        var (window, model) = Open(sample);
        model.Themes.ChooseCommand.Execute(model.Themes.Choices.Single(c => c.Theme?.Id == theme));
        window.Width = width;
        window.Height = height;
        model.SelectedCell = 8;
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, $"board-{theme}-{width}");
        var last = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Themes");
        Assert.True(last.TranslatePoint(new Point(0, last.Bounds.Height), window)!.Value.Y <= height, "The last button must fit in the window.");
        window.Close();
    }

    [AvaloniaFact]
    public void Editing_a_theme_checks_it_and_keeps_it()
    {
        var (window, model) = Open(new Game(Puzzle));
        ClickButton(window, b => b.Content is "Themes");
        Assert.False(model.IsPlaying);
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, "themes");
        ClickButton(window, b => b.Content is "Copy and edit");

        var themes = model.Themes;
        Assert.True(themes.IsEditing);
        Assert.Equal("Save", themes.SaveLabel);
        themes.Name = "Mine";
        themes.Fields.Single(f => f.Colour == ThemeColour.Entered).Value = Color.Parse("#9FC5FF");
        Assert.Equal("Save anyway", themes.SaveLabel);
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, "editor");

        ClickButton(window, b => b.DataContext is ReadabilityProblem);
        Assert.Empty(themes.Problems);
        ClickButton(window, b => b.Content is "Save");
        Assert.False(themes.IsEditing);
        Assert.Equal("Mine", themes.Current.Name);
        Press(window, PhysicalKey.Escape);
        Assert.True(model.IsPlaying);
        window.Close();

        // It is still there after a restart, and the app is wearing it.
        var again = Open().Model.Themes;
        Assert.Equal("Mine", again.Current.Name);
        Assert.Equal(again.Current.Entered, ((ISolidColorBrush)Application.Current!.Resources["EnteredBrush"]!).Color);

        again.DeleteCommand.Execute(null);
        Assert.Equal("Mine", again.Current.Name); // The first press only asks.
        again.DeleteCommand.Execute(null);
        Assert.True(again.Current.IsBuiltIn);
    }

    [AvaloniaFact]
    public void Typing_a_theme_name_does_not_play_the_game()
    {
        var (window, model) = Open(new Game(Puzzle));
        ClickButton(window, b => b.Content is "Themes");
        ClickButton(window, b => b.Content is "Copy and edit");
        window.GetVisualDescendants().OfType<TextBox>().First(t => t.IsEffectivelyVisible && t.DataContext is ThemesViewModel).Focus();
        window.KeyTextInput("5");
        Press(window, PhysicalKey.Digit5);
        Assert.Contains("5", model.Themes.Name, StringComparison.Ordinal);
        Assert.Equal(Puzzle.Givens, model.Game!.Values);
        Press(window, PhysicalKey.Escape);
        Assert.False(model.Themes.IsEditing);
        window.Close();
    }

    [AvaloniaFact]
    public void Damaged_settings_are_set_aside()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, "damaged");
        Assert.True(new ThemeManager(Application.Current!, SettingsFile).MatchesSystem);
        Assert.Equal("damaged", File.ReadAllText(SettingsFile + ".unreadable"));
    }
}
