using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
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

/// <summary>A clock that always says noon on Friday 1 January 2027.</summary>
internal sealed class NewYear : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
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
        var model = new GameViewModel(store, new PlayStore(Path.GetDirectoryName(SaveFile)!), themes, new NewYear());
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
        var data = new TheoryData<string, int, int> { { "light", 720, 640 } };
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
        var last = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Statistics");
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

    private static async Task WaitFor(Func<bool> done)
    {
        for (var i = 0; i < 500 && !done(); i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.True(done());
    }

    private static void Solve(MainWindow window, GameViewModel model)
    {
        var solution = model.Game!.Puzzle.Solution;
        for (var cell = 0; cell < solution.Count; cell++)
            if (model.Game.Values[cell] == 0)
            {
                model.SelectedCell = cell;
                Press(window, PhysicalKey.Digit1 + solution[cell] - 1);
            }
        Assert.True(model.IsSolved);
    }

    [AvaloniaTheory]
    [InlineData("mini4", Level.Beginner)]
    [InlineData("mini6", Level.Expert)]
    [InlineData("diagonal", Level.Medium)]
    [InlineData("jigsaw", Level.Hard)]
    [InlineData("killer", Level.Medium)]
    [InlineData("killer", Level.Beginner)]
    public async Task Every_game_type_can_be_played_to_the_end(string id, Level level)
    {
        var (window, model) = Open();
        ClickButton(window, b => b.CommandParameter is GameType t && t.Id == id);
        ClickButton(window, b => b.Content is Level l && l == level);
        await WaitFor(() => model.Game is not null);
        Assert.Equal(id, model.Game!.Type.Id);
        Assert.Equal(level, model.Game.Puzzle.Level);
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, $"type-{id}-{level}");
        ClickCell(window, model.Game.Type.CellCount - 1);
        Assert.Equal(model.Game.Type.CellCount - 1, model.SelectedCell);
        Solve(window, model);
        Assert.Equal(id, Assert.Single(new PlayStore(Path.GetDirectoryName(SaveFile)!).Statistics.Summaries()).Type.Id);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Daily_puzzle_is_offered_once_and_starts_a_streak()
    {
        var (window, model) = Open();
        ClickButton(window, b => b.Content is string s && s.StartsWith("Today", StringComparison.Ordinal));
        await WaitFor(() => model.Game is not null);
        Assert.Equal(PuzzleGenerator.Daily(new DateOnly(2027, 1, 1)).Givens, model.Game!.Puzzle.Givens);
        Assert.Equal("Daily puzzle, 1 Jan · Hard", model.Title);

        // Choosing it again carries on instead of starting over.
        model.SelectedCell = model.Game.Values.ToList().IndexOf(0);
        Press(window, PhysicalKey.Digit1);
        var before = model.Game;
        ClickButton(window, b => b.Content is "New game");
        ClickButton(window, b => b.Content is string s && s.StartsWith("Today", StringComparison.Ordinal));
        Assert.Same(before, model.Game);
        Assert.True(model.IsPlaying);

        Press(window, PhysicalKey.Delete);
        Solve(window, model);
        ClickButton(window, b => b.Content is "New game" && b.Classes.Contains("accent"));
        Assert.True(model.IsDailySolved);
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, "new-game-daily-done");
        Assert.Contains("streak: 1 day.", model.Statistics.Streak, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact]
    public void Hints_explain_each_step_and_then_enter_the_digit()
    {
        // Skip ahead to a position whose next hint needs several steps.
        var puzzle = PuzzleGenerator.Generate(GameType.Classic, Level.Hard, 3);
        var game = new Game(puzzle);
        while (Engine.Solving.HintProvider.Next(puzzle, game.Values).Steps is { Count: 1 } steps)
            game.Enter(steps[0].Placements[0].Cell, steps[0].Placements[0].Digit);
        var (window, model) = Open(game);
        var filled = model.Game!.Values.Count(d => d != 0);

        Press(window, PhysicalKey.H);
        Assert.Contains("Step 1 of", model.Hint!.Progress, StringComparison.Ordinal);
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, "hint");
        for (var i = 0; i < 50 && model.Hint?.Placement is null; i++)
            Press(window, PhysicalKey.H);
        var move = model.Hint!.Placement!.Value;
        ClickButton(window, b => b.Content is string s && s == $"Enter {move.Digit}");
        Assert.Equal(puzzle.Solution[move.Cell], model.Game.Values[move.Cell]);
        Assert.Equal(filled + 1, model.Game.Values.Count(d => d != 0));
        Assert.Null(model.Hint);
        Assert.Equal(1, model.Game.Hints);
        window.Close();
    }

    [AvaloniaFact]
    public void Hints_point_out_a_mistake_first()
    {
        var game = new Game(Puzzle);
        game.Enter(FirstEmpty, Puzzle.Solution[FirstEmpty] % 9 + 1);
        var (window, model) = Open(game);
        ClickButton(window, b => b.Content is "Hint");
        Assert.Equal([FirstEmpty], model.Hint!.Cells);
        ClickButton(window, b => b.Content is "OK");
        Assert.Null(model.Hint);
        window.Close();
    }

    [AvaloniaFact]
    public void Help_choices_are_remembered_for_each_level()
    {
        var (window, model) = Open(new Game(Puzzle));
        Assert.True(model.AllowHints);
        Assert.False(model.ShowMistakes);
        model.AllowHints = false;
        model.ShowMistakes = true;
        model.FillNotes = true;
        Assert.Contains(Enumerable.Range(1, 9), d => model.Game!.HasNote(FirstEmpty, d));
        Press(window, PhysicalKey.H);
        Assert.Null(model.Hint);
        window.Close();

        var play = new PlayStore(Path.GetDirectoryName(SaveFile)!);
        Assert.Equal(new Help(true, true, false), play.HelpFor(Level.Medium));
        Assert.Equal(Help.For(Level.Hard), play.HelpFor(Level.Hard));
    }

    [AvaloniaFact]
    public void Statistics_are_shown()
    {
        var store = new PlayStore(Path.GetDirectoryName(SaveFile)!);
        foreach (var (type, level, seconds, hints) in new[] { (GameType.Classic, Level.Easy, 411, 0), (GameType.Classic, Level.Hard, 1502, 2), (GameType.Mini4, Level.Beginner, 38, 0), (GameType.Diagonal, Level.Medium, 3905, 0) })
        {
            var puzzle = PuzzleGenerator.Generate(type, level, 1);
            var game = new Game(puzzle) { Elapsed = TimeSpan.FromSeconds(seconds), Hints = hints, Daily = type == GameType.Classic ? new DateOnly(2027, 1, 1) : null };
            for (var cell = 0; cell < type.CellCount; cell++)
                game.Enter(cell, puzzle.Solution[cell]);
            store.Statistics.Add(game);
        }
        Assert.True(store.SaveStatistics());

        var (window, model) = Open(new Game(Puzzle));
        ClickButton(window, b => b.Content is "Statistics");
        Dispatcher.UIThread.RunJobs();
        Screenshot(window, "statistics");
        Assert.Equal(4, model.Statistics.Rows.Count);
        Assert.Contains(model.Statistics.Rows, r => r is { Best: "–", Average: "25:02" });
        Press(window, PhysicalKey.Escape);
        Assert.True(model.IsPlaying);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Your_own_puzzle_can_be_typed_checked_and_played()
    {
        var earlier = new Game(Puzzle);
        earlier.Enter(FirstEmpty, 1);
        var (window, model) = Open(earlier);
        model.ChooseNewCommand.Execute(null);
        ClickButton(window, b => b.CommandParameter is GameType { Id: "killer" });
        Assert.False(model.CanEnterOwn);
        ClickButton(window, b => b.CommandParameter is GameType { Id: "mini4" });
        Screenshot(window, "new-game-own");
        ClickButton(window, b => b.Content is "Enter your own Mini 4×4 puzzle");
        Assert.True(model.IsEntering);

        Press(window, PhysicalKey.Digit1);
        Press(window, PhysicalKey.Digit0);
        Press(window, PhysicalKey.Digit1);
        Assert.Equal(3, model.SelectedCell);
        Assert.Equal([1, 0, 1], model.Game!.Values.Take(3));
        ClickButton(window, b => b.Content is "Check and play");
        await WaitFor(() => !model.IsGenerating);
        Assert.Contains("break a rule", model.EntryText, StringComparison.Ordinal);
        Screenshot(window, "own-problem");

        // Cancelling brings the earlier game back untouched, also on disk.
        Press(window, PhysicalKey.Escape);
        Assert.False(model.IsEntering);
        Assert.Equal(1, model.Game.Values[FirstEmpty]);
        Assert.Equal(GameType.Classic, new GameStore(SaveFile).Load()!.Type);

        ClickButton(window, b => b.Content is "Enter your own Mini 4×4 puzzle");
        await window.Clipboard!.SetTextAsync("1... ..3. .4.. ...2");
        Press(window, PhysicalKey.V, RawInputModifiers.Control);
        await WaitFor(() => model.Game.Values[15] == 2);
        ClickButton(window, b => b.Content is "Check and play");
        await WaitFor(() => !model.IsEntering);
        Assert.StartsWith("Your own Mini 4×4", model.Title, StringComparison.Ordinal);
        Assert.True(model.Game.IsGiven(0));
        Solve(window, model);
        Assert.Empty(new PlayStore(Path.GetDirectoryName(SaveFile)!).Statistics.Summaries());
        window.Close();
    }

    [AvaloniaFact]
    public void A_digit_key_is_marked_once_all_of_that_digit_is_placed()
    {
        var (window, model) = Open(new Game(Puzzle));
        Assert.False(model.ShowMistakes); // The default for Medium.
        int[] homes = [.. Enumerable.Range(0, 81).Where(c => Puzzle.Solution[c] == 5 && Puzzle.Givens[c] == 0)];
        foreach (var cell in homes)
        {
            Assert.False(model.Digits[4].IsDone);
            model.SelectedCell = cell;
            Press(window, PhysicalKey.Digit5);
        }
        Assert.True(model.Digits[4].IsDone);
        Assert.Equal("5, all placed", model.Digits[4].Label);
        Assert.DoesNotContain(model.Digits, d => d.IsDone && d.Digit != 5 && model.Game!.Remaining(d.Digit) > 0);
        Screenshot(window, "digit-done");

        // One too many is a visible clash, so the key goes back.
        model.SelectedCell = Enumerable.Range(0, 81).First(c => model.Game!.Values[c] == 0);
        Press(window, PhysicalKey.Digit5);
        Assert.False(model.Digits[4].IsDone);
        window.Close();
    }

    [AvaloniaFact]
    public void A_hidden_mistake_is_not_given_away_by_the_digit_key()
    {
        // Mini 4x4 with a 1 in each row, column and box, but not where the solution has them.
        var puzzle = new Puzzle(GameType.Mini4, Level.Beginner, 0, Engine.Grid.Parse(GameType.Mini4, "................"), Engine.Grid.Parse(GameType.Mini4, "1234341221434321"));
        var game = new Game(puzzle);
        foreach (var cell in new[] { 1, 7, 8, 14 })
            game.Enter(cell, 1);
        var (window, model) = Open();
        model.Show(game);
        model.ShowMistakes = false;
        Assert.True(model.Digits[0].IsDone);
        model.ShowMistakes = true;
        Assert.False(model.Digits[0].IsDone);
        window.Close();
    }
}
