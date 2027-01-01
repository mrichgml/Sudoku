using Sudoku.Engine.Generation;
using Sudoku.Engine.Play;

namespace Sudoku.Engine.Tests;

public class StatisticsTests
{
    private static readonly Puzzle Puzzle = PuzzleGenerator.Generate(GameType.Mini4, Level.Beginner, 1);
    private readonly Statistics _statistics = new();

    private void Finish(int seconds, int hints = 0, DateOnly? daily = null)
    {
        var game = new Game(Puzzle) { Elapsed = TimeSpan.FromSeconds(seconds), Hints = hints, Daily = daily };
        for (var cell = 0; cell < 16; cell++)
            game.Enter(cell, Puzzle.Solution[cell]);
        _statistics.Add(game);
    }

    [Fact]
    public void Best_time_ignores_games_with_hints()
    {
        Finish(60);
        Finish(90);
        Finish(30, hints: 1);
        var summary = Assert.Single(_statistics.Summaries());
        Assert.Equal(3, summary.Finished);
        Assert.Equal(TimeSpan.FromSeconds(60), summary.Best);
        Assert.Equal(TimeSpan.FromSeconds(60), summary.Average);
    }

    [Fact]
    public void Unfinished_games_do_not_count() => Assert.Throws<ArgumentException>(() => _statistics.Add(new Game(Puzzle)));

    [Fact]
    public void Streaks_follow_the_daily_puzzle()
    {
        DateOnly Day(int d) => new(2027, 1, d);
        foreach (var d in new[] { 1, 2, 3, 3, 6, 7 })
            Finish(10, daily: Day(d));
        Finish(10);
        Assert.Equal(3, _statistics.LongestStreak());
        Assert.Equal(2, _statistics.CurrentStreak(Day(7)));
        Assert.Equal(2, _statistics.CurrentStreak(Day(8))); // Today's is not solved yet, so the streak is still alive.
        Assert.Equal(0, _statistics.CurrentStreak(Day(9)));
    }

    [Fact]
    public void Text_round_trips()
    {
        Finish(61, hints: 2, daily: new(2027, 1, 1));
        Finish(5);
        var copy = Statistics.Read(_statistics.Write())!;
        Assert.Equal(_statistics.Summaries(), copy.Summaries());
        Assert.True(copy.HasSolvedDaily(new(2027, 1, 1)));
        Assert.Null(Statistics.Read("{}"));
        Assert.Null(Statistics.Read("damaged"));
    }

    [Fact]
    public void Filling_notes_shows_exactly_what_the_rules_allow()
    {
        var game = new Game(Puzzle);
        Assert.True(game.FillNotes());
        Assert.False(game.FillNotes());
        for (var cell = 0; cell < 16; cell++)
            for (var digit = 1; digit <= 4; digit++)
                Assert.Equal(game.Values[cell] == 0 && !Puzzle.Type.PeersOf(cell).ToArray().Any(p => game.Values[p] == digit), game.HasNote(cell, digit));
    }

    [Fact]
    public void Daily_date_and_hints_are_saved_and_older_saves_still_open()
    {
        var game = new Game(Puzzle) { Daily = new(2027, 1, 1), Hints = 3 };
        var text = SavedGame.Write(game);
        var copy = SavedGame.Read(text)!;
        Assert.Equal((game.Daily, 3), (copy.Daily, copy.Hints));

        var older = text.Replace(",\"hints\":3,\"daily\":\"2027-01-01\"", "", StringComparison.Ordinal);
        Assert.NotEqual(text, older);
        Assert.Null(SavedGame.Read(older)!.Daily);
    }
}
