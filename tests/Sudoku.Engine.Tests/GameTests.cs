using Sudoku.Engine.Generation;
using Sudoku.Engine.Play;

namespace Sudoku.Engine.Tests;

public class GameTests
{
    private static readonly Puzzle Puzzle = PuzzleGenerator.Generate(GameType.Classic, Level.Easy, 5);
    private readonly Game _game = new(Puzzle);
    private readonly int _cell = Puzzle.Givens.ToList().IndexOf(0);

    [Fact]
    public void Givens_cannot_be_changed()
    {
        var given = Puzzle.Givens.ToList().FindIndex(d => d != 0);
        Assert.False(_game.Enter(given, 1));
        Assert.False(_game.Erase(given));
        Assert.False(_game.ToggleNote(given, 1));
        Assert.Equal(Puzzle.Givens, _game.Values);
    }

    [Fact]
    public void Entering_the_same_digit_again_clears_it()
    {
        _game.Enter(_cell, 4);
        Assert.Equal(4, _game.Values[_cell]);
        _game.Enter(_cell, 4);
        Assert.Equal(0, _game.Values[_cell]);
    }

    [Fact]
    public void Entering_a_digit_tidies_notes_and_undo_restores_them()
    {
        var peer = Puzzle.Type.PeersOf(_cell).ToArray().First(c => Puzzle.Givens[c] == 0);
        _game.ToggleNote(peer, 4);
        _game.ToggleNote(peer, 5);
        _game.ToggleNote(_cell, 7);

        _game.Enter(_cell, 4);
        Assert.False(_game.HasNote(peer, 4));
        Assert.True(_game.HasNote(peer, 5));
        Assert.False(_game.HasNote(_cell, 7));

        Assert.True(_game.Undo());
        Assert.Equal(0, _game.Values[_cell]);
        Assert.True(_game.HasNote(peer, 4));
        Assert.True(_game.HasNote(_cell, 7));

        Assert.True(_game.Redo());
        Assert.Equal(4, _game.Values[_cell]);
        Assert.False(_game.HasNote(peer, 4));
    }

    [Fact]
    public void A_new_move_discards_undone_ones()
    {
        _game.Enter(_cell, 4);
        _game.Undo();
        _game.Enter(_cell, 5);
        Assert.False(_game.CanRedo);
        _game.Undo();
        Assert.Equal(0, _game.Values[_cell]);
        Assert.False(_game.CanUndo);
    }

    [Fact]
    public void Repeated_digits_are_conflicts()
    {
        var peer = Puzzle.Type.PeersOf(_cell).ToArray().First(c => Puzzle.Givens[c] != 0);
        Assert.False(_game.IsConflict(peer));
        _game.Enter(_cell, Puzzle.Givens[peer]);
        Assert.True(_game.IsConflict(_cell));
        Assert.True(_game.IsConflict(peer));
    }

    [Fact]
    public void Filling_in_the_solution_ends_the_game()
    {
        for (var cell = 0; cell < 81; cell++)
            _game.Enter(cell, Puzzle.Solution[cell]);
        Assert.True(_game.IsSolved);
        Assert.False(_game.CanUndo);
        Assert.False(_game.Erase(_cell));
        Assert.All(Enumerable.Range(1, 9), d => Assert.Equal(0, _game.Remaining(d)));
        Assert.True(SavedGame.Read(SavedGame.Write(_game))!.IsSolved);
    }

    [Fact]
    public void A_saved_game_resumes_where_it_stopped()
    {
        _game.ToggleNote(_cell, 2);
        _game.Enter(_cell, 4);
        _game.Enter(_cell, 6);
        _game.Undo();
        _game.Elapsed = TimeSpan.FromSeconds(83.5);

        var resumed = SavedGame.Read(SavedGame.Write(_game))!;
        Assert.Equal(_game.Values, resumed.Values);
        Assert.Equal(_game.Elapsed, resumed.Elapsed);
        Assert.Equal(Puzzle.Solution, resumed.Puzzle.Solution);
        Assert.Equal(Puzzle.Level, resumed.Puzzle.Level);
        Assert.True(resumed.Redo());
        Assert.Equal(6, resumed.Values[_cell]);
        resumed.Undo();
        resumed.Undo();
        Assert.True(resumed.HasNote(_cell, 2));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void Damaged_text_is_not_a_game(string text) => Assert.Null(SavedGame.Read(text));

    [Theory]
    [InlineData("\"version\":1", "\"version\":2")]
    [InlineData("\"done\":1", "\"done\":9")]
    [InlineData("\"type\":\"classic\"", "\"type\":null")]
    [InlineData("\"type\":\"classic\"", "\"type\":\"unknown\"")]
    [InlineData("\"moves\":[[[", "\"moves\":[[[9")]
    [InlineData("\"moves\":[[[", "\"moves\":[null,[[")]
    public void Altered_saves_are_refused(string from, string to)
    {
        _game.Enter(_cell, 4);
        var text = SavedGame.Write(_game);
        Assert.Contains(from, text, StringComparison.Ordinal);
        Assert.Null(SavedGame.Read(text.Replace(from, to, StringComparison.Ordinal)));
    }

    [Fact]
    public void A_saved_Jigsaw_keeps_its_regions()
    {
        var puzzle = PuzzleGenerator.Generate(GameType.Jigsaw, Level.Easy, 5);
        var text = SavedGame.Write(new Game(puzzle));
        Assert.Equal(puzzle.Type.Regions, SavedGame.Read(text)!.Type.Regions);
        Assert.Null(SavedGame.Read(text.Replace("\"regions\":\"", "\"regions\":\"1", StringComparison.Ordinal)));
        Assert.Null(SavedGame.Read(text.Replace("\"regions\"", "\"other\"", StringComparison.Ordinal)));
        Assert.Null(SavedGame.Read(text.Replace("\"jigsaw\"", "\"classic\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_Killer_game_checks_totals_and_keeps_its_cages()
    {
        var puzzle = PuzzleGenerator.Generate(GameType.Killer, Level.Easy, 1);
        var game = new Game(puzzle);
        var cage = puzzle.Type.Cages.First(c => c.Cells.Count == 2 && c.Sum is > 4 and < 16);
        int a = cage.Cells[0], b = cage.Cells[1];
        game.Enter(a, puzzle.Solution[a]);
        Assert.False(game.IsConflict(a));
        game.Enter(b, Enumerable.Range(1, 9).First(d => d != puzzle.Solution[a] && d != puzzle.Solution[b]));
        Assert.True(game.IsConflict(a));
        game.Enter(b, puzzle.Solution[b]);
        Assert.False(game.IsConflict(a));

        game.FillNotes();
        foreach (var cell in Enumerable.Range(0, 81).Where(c => game.Values[c] == 0))
            Assert.True(game.HasNote(cell, puzzle.Solution[cell]));
        foreach (var pair in puzzle.Type.Cages.Where(c => c.Cells.Count == 2 && game.Values[c.Cells[0]] == 0))
            for (var digit = 1; digit <= 9; digit++)
                if (pair.Sum - digit is < 1 or > 9)
                    Assert.False(game.HasNote(pair.Cells[0], digit));

        var text = SavedGame.Write(game);
        Assert.Equal(puzzle.Type.CageText, SavedGame.Read(text)!.Type.CageText);
        Assert.Null(SavedGame.Read(text.Replace("\"cages\"", "\"other\"", StringComparison.Ordinal)));
    }
}
