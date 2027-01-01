using System.Text.Json;
using System.Text.Json.Serialization;
using Sudoku.Engine.Solving;

namespace Sudoku.Engine.Play;

/// <summary>Turns a game into text and back, including its undo history.</summary>
public static class SavedGame
{
    private const int FormatVersion = 1;

    public static string Write(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return JsonSerializer.Serialize(new SavedGameData(
            FormatVersion, game.Type.Id, game.Puzzle.Level, game.Puzzle.Seed, Grid.Format(game.Puzzle.Givens),
            [.. game.Moves.Select(m => m.Select(c => new[] { c.Cell, c.OldValue, c.OldNotes, c.NewValue, c.NewNotes }).ToArray())],
            game.MovesDone, game.Elapsed.TotalSeconds, game.Hints, game.Daily, game.Type.Regions, game.Type.CageText, game.IsOwn), SavedGameJson.Default.SavedGameData);
    }

    /// <summary>The only solution, or null. Logic is used for Killer, where a search can take many seconds.</summary>
    private static IReadOnlyList<int>? Solve(GameType type, int[] givens)
    {
        if (type.Cages.Count == 0)
            return FastSolver.HasUniqueSolution(type, givens) ? FastSolver.Solve(type, givens) : null;
        return LogicSolver.Solve(type, givens) is { IsSolved: true } result ? result.Values : null;
    }

    /// <summary>Returns null when the text is damaged or comes from a newer version.</summary>
    public static Game? Read(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize(text, SavedGameJson.Default.SavedGameData) is not { Version: FormatVersion } data)
                return null;
            var type = data.Regions is not null ? GameType.WithRegions(data.Regions)
                : data.Cages is not null ? GameType.WithCages(data.Cages) : GameType.FromId(data.Type);
            if (type.Id != data.Type || (type.Id == GameType.Jigsaw.Id && data.Regions is null) || (type.Id == GameType.Killer.Id && data.Cages is null))
                return null;
            var givens = Grid.Parse(type, data.Givens);
            // A typed-in puzzle can have a level that the generator does not offer for its type.
            if (!(data.Own ? Enum.IsDefined(data.Level) : type.Levels.Contains(data.Level)) || Solve(type, givens) is not { } solution
                || data.Done < 0 || data.Done > data.Moves.Length || data.Seconds is not (>= 0 and < 1e9) || data.Hints < 0)
                return null;

            bool IsValid(int[] c) => c.Length == 5 && c[0] >= 0 && c[0] < type.CellCount && givens[c[0]] == 0
                && c[1] >= 0 && c[1] <= type.Size && c[3] >= 0 && c[3] <= type.Size
                && (c[2] & ~type.AllDigits) == 0 && (c[4] & ~type.AllDigits) == 0;
            if (!data.Moves.All(m => m is not null && m.All(c => c is not null && IsValid(c))))
                return null;

            var puzzle = new Puzzle(type, data.Level, data.Seed, givens, solution);
            return new(puzzle, data.Moves.Select(m => m.Select(c => new CellChange(c[0], c[1], c[2], c[3], c[4])).ToArray()),
                data.Done, TimeSpan.FromSeconds(data.Seconds)) { Hints = data.Hints, Daily = data.Daily, IsOwn = data.Own };
        }
        catch (Exception e) when (e is JsonException or FormatException or ArgumentException)
        {
            return null;
        }
    }
}

internal sealed record SavedGameData(
    [property: JsonRequired] int Version,
    [property: JsonRequired] string Type,
    [property: JsonRequired] Level Level,
    [property: JsonRequired] ulong Seed,
    [property: JsonRequired] string Givens,
    [property: JsonRequired] int[][][] Moves,
    [property: JsonRequired] int Done,
    [property: JsonRequired] double Seconds,
    int Hints = 0,
    DateOnly? Daily = null,
    string? Regions = null,
    string? Cages = null,
    bool Own = false);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(SavedGameData))]
internal sealed partial class SavedGameJson : JsonSerializerContext;
