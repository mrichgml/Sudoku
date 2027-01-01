using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sudoku.Engine.Play;

/// <param name="Type">The id of the game type.</param>
/// <param name="Level">The puzzle's level.</param>
/// <param name="Seconds">Playing time, without pauses.</param>
/// <param name="Hints">How many hints the player asked for.</param>
/// <param name="Daily">The date, when it was a daily puzzle.</param>
public sealed record GameResult(
    [property: JsonRequired] string Type,
    [property: JsonRequired] Level Level,
    [property: JsonRequired] double Seconds,
    int Hints = 0,
    DateOnly? Daily = null);

/// <param name="Best">The fastest time without hints, or null when every game used them.</param>
public sealed record GameSummary(GameType Type, Level Level, int Finished, TimeSpan? Best, TimeSpan Average);

/// <summary>Every finished game, and what can be said about them.</summary>
public sealed class Statistics
{
    private const int FormatVersion = 1;
    private readonly List<GameResult> _results = [];

    public int Finished => _results.Count;

    public void Add(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (!game.IsSolved)
            throw new ArgumentException("Only finished games count.", nameof(game));
        _results.Add(new(game.Type.Id, game.Puzzle.Level, game.Elapsed.TotalSeconds, game.Hints, game.Daily));
    }

    public IReadOnlyList<GameSummary> Summaries() =>
    [
        .. from type in GameType.All
           from level in type.Levels
           let games = _results.Where(r => r.Type == type.Id && r.Level == level).ToArray()
           where games.Length > 0
           let clean = games.Where(r => r.Hints == 0).ToArray()
           select new GameSummary(type, level, games.Length,
               clean.Length == 0 ? null : TimeSpan.FromSeconds(clean.Min(r => r.Seconds)),
               TimeSpan.FromSeconds(games.Average(r => r.Seconds)))
    ];

    public bool HasSolvedDaily(DateOnly date) => _results.Any(r => r.Daily == date);

    /// <summary>Daily puzzles solved without missing a day. Today only counts once it is solved.</summary>
    public int CurrentStreak(DateOnly today)
    {
        var day = HasSolvedDaily(today) ? today : today.AddDays(-1);
        var count = 0;
        for (; HasSolvedDaily(day); day = day.AddDays(-1))
            count++;
        return count;
    }

    public int LongestStreak()
    {
        int longest = 0, run = 0;
        DateOnly? last = null;
        foreach (var day in _results.Select(r => r.Daily).OfType<DateOnly>().Distinct().Order())
        {
            run = last?.AddDays(1) == day ? run + 1 : 1;
            longest = Math.Max(longest, run);
            last = day;
        }
        return longest;
    }

    public string Write() => JsonSerializer.Serialize(new StatisticsData(FormatVersion, [.. _results]), StatisticsJson.Default.StatisticsData);

    /// <summary>Returns null when the text is damaged or comes from a newer version.</summary>
    public static Statistics? Read(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize(text, StatisticsJson.Default.StatisticsData) is not { Version: FormatVersion } data
                || data.Results.Any(r => r is null || r.Seconds is not (>= 0 and < 1e9) || r.Hints < 0))
                return null;
            var statistics = new Statistics();
            statistics._results.AddRange(data.Results);
            return statistics;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

internal sealed record StatisticsData([property: JsonRequired] int Version, [property: JsonRequired] GameResult[] Results);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    RespectNullableAnnotations = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(StatisticsData))]
internal sealed partial class StatisticsJson : JsonSerializerContext;
