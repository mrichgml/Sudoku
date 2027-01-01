using Sudoku.Engine.Play;

namespace Sudoku.App;

public sealed record StatisticsRow(string Name, int Finished, string Best, string Average);

/// <summary>The player's statistics as words, ready to show.</summary>
public sealed class StatisticsView(Statistics statistics, DateOnly today)
{
    public IReadOnlyList<StatisticsRow> Rows { get; } =
    [
        .. statistics.Summaries().Select(s => new StatisticsRow(
            $"{s.Type.Name} · {s.Level}", s.Finished, s.Best is { } best ? Time(best) : "–", Time(s.Average)))
    ];

    public bool IsEmpty => Rows.Count == 0;

    public string Streak { get; } = statistics.LongestStreak() == 0
        ? "Solve the daily puzzle to start a streak."
        : $"Daily puzzle streak: {Days(statistics.CurrentStreak(today))}. Longest: {Days(statistics.LongestStreak())}.";

    public static string Time(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
        : $"{time.Minutes}:{time.Seconds:00}";

    private static string Days(int count) => count == 1 ? "1 day" : $"{count} days";
}
