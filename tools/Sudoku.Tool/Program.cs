using System.Diagnostics;
using System.Text.Json;
using Sudoku.Engine;
using Sudoku.Engine.Generation;
using Sudoku.Engine.Solving;

const string Usage = """
    sudoku-tool generate [--type classic] [--level medium] [--count 1] [--seed 1] [--out file.json]
    sudoku-tool rate     [--type classic] --puzzle <one character per cell, '.' for empty> [--regions <digits>] [--cages <text>]
    sudoku-tool measure  [--type all] [--level all] [--count 100] [--seed 1]

    Types:  classic, mini4, mini6, diagonal, jigsaw, killer
            To rate a jigsaw, give --regions: one digit per cell. To rate a killer, give --cages: "17:0,1 6:2,3,12 ...".
    Levels: beginner, easy, medium, hard, expert
    """;

try
{
    var options = ReadOptions(args.Skip(1).ToArray());
    string Option(string name, string fallback) => options.GetValueOrDefault(name, fallback);
    var count = int.Parse(Option("count", args.FirstOrDefault() == "measure" ? "100" : "1"));
    var seed = ulong.Parse(Option("seed", "1"));

    switch (args.FirstOrDefault())
    {
        case "generate":
            return Generate(GameType.FromId(Option("type", "classic")), ParseLevel(Option("level", "medium")), count, seed, options.GetValueOrDefault("out"));
        case "rate":
            return Rate(options.TryGetValue("regions", out var regions) ? GameType.WithRegions(regions)
                : options.TryGetValue("cages", out var cages) ? GameType.WithCages(cages) : GameType.FromId(Option("type", "classic")), Option("puzzle", ""));
        case "measure":
            var types = Option("type", "all") is var t && t == "all" ? GameType.All : [GameType.FromId(t)];
            var only = Option("level", "all") is var l && l == "all" ? (Level?)null : ParseLevel(l);
            return Measure(types, only, count, seed);
        default:
            Console.WriteLine(Usage);
            return args.Length == 0 ? 0 : 1;
    }
}
catch (Exception e) when (e is ArgumentException or FormatException or OverflowException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static int Generate(GameType type, Level level, int count, ulong seed, string? file)
{
    var puzzles = Enumerable.Range(0, count).AsParallel().AsOrdered()
        .Select(i => PuzzleGenerator.Generate(type, level, seed + (ulong)i)).ToArray();
    if (file is null)
    {
        foreach (var p in puzzles)
            Console.WriteLine(Grid.Format(p.Givens) + (p.Type.Regions is { } r ? $" --regions {r}" : "") + (p.Type.CageText is { } c ? $" --cages \"{c}\"" : ""));
        return 0;
    }

    var set = new
    {
        generatorVersion = PuzzleGenerator.Version,
        type = type.Id,
        level = level.ToString().ToLowerInvariant(),
        puzzles = puzzles.Select(p => new { seed = p.Seed, givens = Grid.Format(p.Givens), regions = p.Type.Regions, cages = p.Type.CageText, solution = Grid.Format(p.Solution) }),
    };
    File.WriteAllText(file, JsonSerializer.Serialize(set, new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }));
    Console.WriteLine($"Wrote {count} {type.Name} {level} puzzles to {file}.");
    return 0;
}

static int Rate(GameType type, string text)
{
    var cells = Grid.Parse(type, text);
    var solutions = FastSolver.CountSolutions(type, cells);
    if (solutions != 1)
    {
        Console.WriteLine(solutions == 0 ? "No solution." : "More than one solution.");
        return 1;
    }
    var result = LogicSolver.Solve(type, cells);
    foreach (var step in result.Steps)
        Console.WriteLine($"{step.Technique,-20} {step.Explanation}");
    Console.WriteLine(result.IsSolved ? $"Level: {result.Level}" : "Needs techniques beyond Expert.");
    return 0;
}

// Checks each puzzle independently of the generator: one solution, the right one, and the right level.
static int Measure(IReadOnlyList<GameType> types, Level? only, int count, ulong seed)
{
    Console.WriteLine($"{"Type",-10} {"Level",-9} {"Wrong",5} {"Givens",8} {"Median ms",10} {"95% ms",8} {"Max ms",8}");
    var wrong = 0;
    foreach (var type in types)
        foreach (var level in type.Levels.Where(l => only is null || l == only))
        {
            PuzzleGenerator.Generate(type, level, seed); // Warm up, so compiling is not timed.
            var results = Enumerable.Range(0, count).AsParallel().Select(i =>
            {
                var watch = Stopwatch.StartNew();
                var p = PuzzleGenerator.Generate(type, level, seed + (ulong)i);
                var ms = watch.Elapsed.TotalMilliseconds;
                var ok = FastSolver.CountSolutions(p.Type, p.Givens) == 1
                    && FastSolver.Solve(p.Type, p.Givens)!.SequenceEqual(p.Solution)
                    && LogicSolver.Rate(p.Type, p.Givens) == level;
                return (ok, ms, givens: p.Givens.Count(d => d != 0));
            }).ToArray();
            var times = results.Select(r => r.ms).Order().ToArray();
            var bad = results.Count(r => !r.ok);
            wrong += bad;
            Console.WriteLine($"{type.Id,-10} {level,-9} {bad,5} {results.Average(r => r.givens),8:F1} {times[times.Length / 2],10:F1} {times[times.Length * 95 / 100],8:F1} {times[^1],8:F1}");
        }
    return wrong == 0 ? 0 : 1;
}

static Level ParseLevel(string text) =>
    Enum.TryParse<Level>(text, ignoreCase: true, out var level) && Enum.IsDefined(level) ? level : throw new ArgumentException($"Unknown level '{text}'.");

static Dictionary<string, string> ReadOptions(string[] args)
{
    var options = new Dictionary<string, string>();
    for (var i = 0; i < args.Length; i += 2)
    {
        if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 == args.Length)
            throw new ArgumentException($"Expected '--name value' at '{args[i]}'.");
        options[args[i][2..]] = args[i + 1];
    }
    return options;
}
