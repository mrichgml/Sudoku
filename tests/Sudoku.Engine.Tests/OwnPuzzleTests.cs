using Sudoku.Engine.Play;
using Sudoku.Engine.Solving;

namespace Sudoku.Engine.Tests;

public class OwnPuzzleTests
{
    private const string Known = "53..7....6..195....98....6.8...6...34..8.3..17...2...6.6....28....419..5....8..79";

    [Fact]
    public void A_good_puzzle_can_be_played_and_saved()
    {
        var (game, problem) = OwnPuzzle.Check(GameType.Classic, OwnPuzzle.Read(GameType.Classic, Known)!);
        Assert.Null(problem);
        Assert.True(game!.IsOwn);
        Assert.Equal(Known, Grid.Format(game.Puzzle.Givens));
        Assert.True(SavedGame.Read(SavedGame.Write(game))!.IsOwn);
    }

    [Fact]
    public void A_puzzle_beyond_every_technique_counts_as_Expert() => Assert.Equal(Level.Expert, OwnPuzzle.Check(GameType.Classic,
        OwnPuzzle.Read(GameType.Classic, "8..........36......7..9.2...5...7.......457.....1...3...1....68..85...1..9....4..")!).Game!.Puzzle.Level);

    [Theory]
    [InlineData("................", "first")]
    [InlineData("11..............", "rule")]
    [InlineData("1234341221434321", "nothing left")]
    [InlineData("1...............", "more than one")]
    [InlineData("12....3.........", "no solution")] // r1c3 and r1c4 need 3 and 4, but r2c3 takes the box's 3.
    public void Problems_are_explained(string text, string expected)
    {
        var (game, problem) = OwnPuzzle.Check(GameType.Mini4, OwnPuzzle.Read(GameType.Mini4, text)!);
        Assert.Null(game);
        Assert.Contains(expected, problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Hopeless_grids_are_given_up_on() => Assert.Null(FastSolver.CountSolutions(GameType.Classic, new int[81], limit: 2, mostSteps: 10));

    [Fact]
    public void Pasted_text_may_have_lines_drawn_around_it()
    {
        Assert.Equal("1...2...3...4...", Grid.Format(OwnPuzzle.Read(GameType.Mini4, "+--+--+\n|1_|__|\r\n|2_|xx|\n+--+--+\n|30|00|\n|4*|**|\n+--+--+")!));
        Assert.Null(OwnPuzzle.Read(GameType.Mini4, "hello"));
        Assert.Null(OwnPuzzle.Read(GameType.Mini4, Known));
    }

    [Fact]
    public void Only_types_without_drawn_shapes_can_be_typed_in()
    {
        Assert.False(OwnPuzzle.Supports(GameType.Jigsaw));
        Assert.Throws<ArgumentException>(() => OwnPuzzle.Blank(GameType.Killer));
        Assert.False(OwnPuzzle.Blank(GameType.Diagonal).IsSolved);
    }
}
