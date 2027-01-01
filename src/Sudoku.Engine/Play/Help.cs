namespace Sudoku.Engine.Play;

/// <param name="ShowMistakes">Mark a digit as soon as it is wrong.</param>
/// <param name="FillNotes">Start each game with every possible note filled in.</param>
/// <param name="Hints">Allow hints.</param>
public sealed record Help(bool ShowMistakes, bool FillNotes, bool Hints)
{
    /// <summary>The help each level starts with. The player can change it.</summary>
    public static Help For(Level level) => level switch
    {
        Level.Beginner => new(true, true, true),
        Level.Easy => new(true, false, true),
        Level.Expert => new(false, false, false),
        _ => new(false, false, true),
    };
}
