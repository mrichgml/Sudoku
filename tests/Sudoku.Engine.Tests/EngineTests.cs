using System.Collections.Concurrent;
using Sudoku.Engine.Generation;
using Sudoku.Engine.Solving;

namespace Sudoku.Engine.Tests;

public class GameTypeTests
{
    [Theory]
    [InlineData("classic", 27)]
    [InlineData("mini4", 12)]
    [InlineData("mini6", 18)]
    [InlineData("diagonal", 29)]
    [InlineData("jigsaw", 27)]
    [InlineData("killer", 27)]
    public void Houses_cover_the_grid_evenly(string id, int houses)
    {
        var type = GameType.FromId(id);
        Assert.Equal(houses, type.Houses.Count);
        Assert.All(type.Houses, h => Assert.Equal(type.Size, h.Cells.Distinct().Count()));
        foreach (var isKind in new Func<House, bool>[] { h => h.Kind == HouseKind.Row, h => h.Kind == HouseKind.Column, h => h.IsBlock })
            Assert.Equal(Enumerable.Range(0, type.CellCount), type.Houses.Where(isKind).SelectMany(h => h.Cells).Order());
    }

    [Fact]
    public void Each_Jigsaw_puzzle_has_its_own_joined_up_regions()
    {
        var puzzles = Enumerable.Range(0, 30).Select(s => PuzzleGenerator.Generate(GameType.Jigsaw, Level.Medium, (ulong)s)).ToArray();
        Assert.Equal(puzzles.Length, puzzles.Select(p => p.Type.Regions).Distinct().Count());
        Assert.All(puzzles, p =>
        {
            var again = GameType.WithRegions(p.Type.Regions!); // Checks that they are joined up.
            Assert.True(Grid.IsSolved(again, p.Solution));
            Assert.NotEqual(Enumerable.Range(0, 81).Select(c => (char)('1' + c / 27 * 3 + c % 9 / 3)), p.Type.Regions!);
        });
    }

    [Fact]
    public void Killer_cages_add_up_and_start_an_empty_grid()
    {
        var puzzle = PuzzleGenerator.Generate(GameType.Killer, Level.Medium, 3);
        Assert.All(puzzle.Givens, d => Assert.Equal(0, d));
        Assert.Equal(Enumerable.Range(0, 81), puzzle.Type.Cages.SelectMany(c => c.Cells).Order());
        Assert.All(puzzle.Type.Cages, c => Assert.Equal(c.Sum, c.Cells.Sum(cell => puzzle.Solution[cell])));
        Assert.Equal(puzzle.Type.CageText, GameType.WithCages(puzzle.Type.CageText!).CageText);

        // Valid as Classic, but the totals no longer match.
        int[] swapped = [.. puzzle.Solution.Select(d => d switch { 1 => 2, 2 => 1, _ => d })];
        Assert.True(Grid.IsSolved(GameType.Classic, swapped));
        Assert.False(Grid.IsSolved(puzzle.Type, swapped));
    }

    [Theory]
    [InlineData("")]
    [InlineData("45:0,1")]
    [InlineData("x:0")]
    [InlineData("5:0,80")]
    [InlineData("5:0,81")]
    [InlineData("3:0,1")] // Leaves cells outside every cage.
    public void Broken_cages_are_refused(string cages) => Assert.Throws<FormatException>(() => GameType.WithCages(cages));

    [Fact]
    public void Broken_regions_are_refused()
    {
        var regions = GameType.Jigsaw.Regions!;
        Assert.Throws<FormatException>(() => GameType.WithRegions(regions[1..]));
        Assert.Throws<FormatException>(() => GameType.WithRegions('2' + regions[1..])); // Ten cells and eight.
        Assert.Throws<FormatException>(() => GameType.WithRegions('9' + regions[1..80] + '1')); // Two lone corners.
    }

    [Fact]
    public void Mini6_boxes_are_two_rows_by_three_columns() =>
        Assert.Equal([3, 4, 5, 9, 10, 11], GameType.Mini6.Houses.Single(h => h is { Kind: HouseKind.Box, Number: 2 }).Cells);

    [Fact]
    public void Diagonal_cells_see_each_other_only_in_Diagonal()
    {
        Assert.True(GameType.Diagonal.Sees(0, 80));
        Assert.True(GameType.Diagonal.Sees(8, 72));
        Assert.False(GameType.Classic.Sees(0, 80));
    }
}

public class GridTests
{
    [Fact]
    public void Text_round_trips() =>
        Assert.Equal("1...2...3...4...", Grid.Format(Grid.Parse(GameType.Mini4, "1... 2... 3... 4...")));

    [Theory]
    [InlineData("1...")]
    [InlineData("5...............")]
    [InlineData("x...............")]
    public void Bad_text_is_rejected(string text) =>
        Assert.Throws<FormatException>(() => Grid.Parse(GameType.Mini4, text));
}

public class FastSolverTests
{
    private const string Known = "53..7....6..195....98....6.8...6...34..8.3..17...2...6.6....28....419..5....8..79";

    [Fact]
    public void Solves_a_published_puzzle() => Assert.Equal(
        "534678912672195348198342567859761423426853791713924856961537284287419635345286179",
        Grid.Format(FastSolver.Solve(GameType.Classic, Grid.Parse(GameType.Classic, Known))!));

    [Fact]
    public void Counts_every_4x4_grid() => // 288 is the established number of 4×4 Sudoku grids.
        Assert.Equal(288, FastSolver.CountSolutions(GameType.Mini4, new int[16], limit: 1000));

    [Fact]
    public void Detects_several_solutions() => Assert.Equal(2, FastSolver.CountSolutions(GameType.Classic, new int[81]));

    [Fact]
    public void Detects_repeated_digits() =>
        Assert.Equal(0, FastSolver.CountSolutions(GameType.Mini4, Grid.Parse(GameType.Mini4, "11..............")));

    [Fact]
    public void Detects_a_dead_end() => // r1c4 can hold nothing: 1, 2 and 3 are in its row and 4 is in its column.
        Assert.Equal(0, FastSolver.CountSolutions(GameType.Mini4, Grid.Parse(GameType.Mini4, "123....4........")));

    [Fact]
    public void Diagonal_rules_are_applied() // Valid as Classic, but its diagonals repeat digits.
    {
        var cells = FastSolver.Solve(GameType.Classic, Grid.Parse(GameType.Classic, Known))!;
        Assert.Equal(1, FastSolver.CountSolutions(GameType.Classic, cells));
        Assert.Equal(0, FastSolver.CountSolutions(GameType.Diagonal, cells));
    }

    [Fact]
    public void Agrees_with_a_plain_backtracking_count()
    {
        for (var i = 0; i < 300; i++)
        {
            var type = i % 2 == 0 ? GameType.Mini4 : GameType.Mini6;
            var random = new Random(i);
            var cells = new int[type.CellCount];
            for (var n = 0; n < type.Size * 2; n++)
                cells[random.Next(cells.Length)] = random.Next(type.Size) + 1;
            Assert.Equal(PlainCount(type, cells, 50), FastSolver.CountSolutions(type, cells, 50));
        }
    }

    private static int PlainCount(GameType type, int[] cells, int limit)
    {
        if (!Grid.IsConsistent(type, cells))
            return 0;
        var cell = Array.IndexOf(cells, 0);
        if (cell < 0)
            return 1;
        var count = 0;
        for (var digit = 1; digit <= type.Size && count < limit; digit++)
        {
            cells[cell] = digit;
            count += PlainCount(type, cells, limit - count);
        }
        cells[cell] = 0;
        return count;
    }
}

public class LogicSolverTests
{
    [Fact]
    public void Published_puzzle_needs_only_singles() => Assert.InRange(
        LogicSolver.Rate(GameType.Classic, Grid.Parse(GameType.Classic, "53..7....6..195....98....6.8...6...34..8.3..17...2...6.6....28....419..5....8..79"))!.Value,
        Level.Beginner, Level.Medium);

    [Fact]
    public void Published_X_Wing_example_needs_an_X_Wing()
    {
        // The X-Wing example from sudokuwiki.org.
        var cells = Grid.Parse(GameType.Classic, "1.....569492.561.8.561.924...964.8.1.64.1....218.356.4.4.5...169.5.614.2621.....5");
        Assert.False(LogicSolver.Solve(GameType.Classic, cells, Level.Hard).IsSolved);
        var result = LogicSolver.Solve(GameType.Classic, cells);
        Assert.True(result.IsSolved);
        Assert.Contains(result.Steps, s => s.Technique == Technique.XWing);
        Assert.Equal(Level.Expert, LogicSolver.Rate(GameType.Classic, cells));
    }

    [Fact]
    public void Famously_hard_puzzle_is_not_given_a_level()
    {
        // Arto Inkala's 2012 puzzle: one solution, but far beyond the techniques here.
        var cells = Grid.Parse(GameType.Classic, "8..........36......7..9.2...5...7.......457.....1...3...1....68..85...1..9....4..");
        Assert.True(FastSolver.HasUniqueSolution(GameType.Classic, cells));
        Assert.Null(LogicSolver.Rate(GameType.Classic, cells));
    }

    [Fact]
    public void Puzzle_with_several_solutions_is_not_given_a_level() =>
        Assert.Null(LogicSolver.Rate(GameType.Mini4, new int[16]));

    /// <summary>A technique is sound when it never rules out a digit of the real solution.</summary>
    [Fact]
    public void Every_technique_is_used_and_never_contradicts_the_solution()
    {
        var used = new ConcurrentDictionary<Technique, int>();
        Parallel.ForEach(
            from type in new[] { GameType.Classic, GameType.Diagonal, GameType.Mini6, GameType.Jigsaw, GameType.Killer }
            from level in type.Levels
            from seed in Enumerable.Range(0, type == GameType.Killer ? 5 : level == Level.Expert ? 200 : 25)
            select (type, level, seed),
            item =>
            {
                var puzzle = PuzzleGenerator.Generate(item.type, item.level, (ulong)item.seed);
                var grid = new CandidateGrid(puzzle.Type, puzzle.Givens);
                while (LogicSolver.NextStep(grid) is { } step)
                {
                    Assert.True(step.Placements.Count + step.Eliminations.Count > 0);
                    Assert.All(step.Placements, p => Assert.Equal(puzzle.Solution[p.Cell], p.Digit));
                    Assert.All(step.Eliminations, e =>
                    {
                        Assert.NotEqual(puzzle.Solution[e.Cell], e.Digit);
                        Assert.True(grid.Allows(e.Cell, e.Digit));
                    });
                    Assert.NotEmpty(step.Explanation);
                    used.AddOrUpdate(step.Technique, 1, (_, n) => n + 1);
                    grid.Apply(step);
                }
                Assert.True(grid.IsComplete);
            });
        Assert.Empty(Enum.GetValues<Technique>().Except(used.Keys));
    }
}

public class PuzzleGeneratorTests
{
    public static TheoryData<string, Level> EveryLevel()
    {
        var data = new TheoryData<string, Level>();
        foreach (var type in GameType.All)
            foreach (var level in type.Levels)
                data.Add(type.Id, level);
        return data;
    }

    [Theory]
    [MemberData(nameof(EveryLevel))]
    public void Puzzles_have_one_solution_the_right_level_and_symmetry(string id, Level level)
    {
        var type = GameType.FromId(id);
        Parallel.For(0, type == GameType.Killer ? 5 : 20, seed =>
        {
            var puzzle = PuzzleGenerator.Generate(type, level, (ulong)seed);
            var rules = puzzle.Type;
            Assert.Equal(id, rules.Id);
            Assert.Equal(1, FastSolver.CountSolutions(rules, puzzle.Givens));
            Assert.True(Grid.IsSolved(rules, puzzle.Solution));
            Assert.All(Enumerable.Range(0, type.CellCount), c => Assert.True(puzzle.Givens[c] == 0 || puzzle.Givens[c] == puzzle.Solution[c]));
            Assert.Equal(level, LogicSolver.Rate(rules, puzzle.Givens));
            Assert.Equal(puzzle.Givens.Select(d => d == 0), puzzle.Givens.Reverse().Select(d => d == 0));
        });
    }

    /// <summary>If this fails, a seed now gives a different puzzle: raise PuzzleGenerator.Version and update it.</summary>
    [Fact]
    public void Seeds_keep_giving_the_same_puzzle()
    {
        Assert.Equal(1, PuzzleGenerator.Version);
        Assert.Equal("..4..365.....4...11..69...4.2......69.7.6.5.24......1.3...54..96...7.....719..4..", Grid.Format(PuzzleGenerator.Generate(GameType.Classic, Level.Medium, 1).Givens));
        Assert.Equal("4:0 16:1,10 21:2,3,11,12 11:4,5 14:6,13,14,15 21:7,8,16,17 23:9,18,27,28 18:19,20,21,22 7:23,24 17:25,26,35 8:29,30,31 8:32,41 24:33,34,43,44 14:36,37,45,46 15:38,39 9:40,49 4:42 12:47,48 16:50,51 8:52,53 21:54,55,64,73 11:56,57 10:58,59,67 10:60,61 10:62,71 10:63,72 7:65,66 15:68,69 1:70 10:74,75 14:76,77 7:78,79 9:80", PuzzleGenerator.Generate(GameType.Killer, Level.Easy, 1).Type.CageText);
        Assert.Equal("1...52.......13.6465.23.......46...5", Grid.Format(PuzzleGenerator.Daily(GameType.Mini6, Level.Easy, new DateOnly(2027, 1, 1)).Givens));
    }

    [Fact]
    public void Daily_puzzles_change_with_the_date()
    {
        string On(int day) => Grid.Format(PuzzleGenerator.Daily(GameType.Classic, Level.Easy, new DateOnly(2027, 1, day)).Givens);
        Assert.NotEqual(On(1), On(2));
    }

    [Fact]
    public void Unavailable_levels_are_refused() =>
        Assert.Throws<ArgumentException>(() => PuzzleGenerator.Generate(GameType.Mini4, Level.Expert, 1));

    [Fact]
    public void Generation_can_be_cancelled() => Assert.Throws<OperationCanceledException>(
        () => PuzzleGenerator.Generate(GameType.Classic, Level.Expert, 1, new CancellationToken(canceled: true)));
}

public class HintProviderTests
{
    private static readonly Puzzle Puzzle = PuzzleGenerator.Generate(GameType.Classic, Level.Hard, 3);

    [Fact]
    public void Following_hints_solves_the_puzzle()
    {
        int[] cells = [.. Puzzle.Givens];
        while (cells.Contains(0))
        {
            var hint = HintProvider.Next(Puzzle, cells);
            Assert.Empty(hint.Mistakes);
            Assert.All(hint.Steps.SkipLast(1), s => Assert.Empty(s.Placements));
            var move = Assert.Single(hint.Steps[^1].Placements);
            cells[move.Cell] = move.Digit;
        }
        Assert.Equal(Puzzle.Solution, cells);
    }

    [Fact]
    public void A_wrong_digit_is_reported_first()
    {
        int[] cells = [.. Puzzle.Givens];
        var empty = Array.IndexOf(cells, 0);
        cells[empty] = Puzzle.Solution[empty] % 9 + 1;
        var hint = HintProvider.Next(Puzzle, cells);
        Assert.Equal([empty], hint.Mistakes);
        Assert.Empty(hint.Steps);
    }
}
