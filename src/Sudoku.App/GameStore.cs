using Sudoku.Engine.Play;

namespace Sudoku.App;

/// <summary>Keeps the current game in one file, so it survives closing the app.</summary>
public sealed class GameStore(string file)
{
    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Sudoku", "game.json");

    /// <summary>Returns null when there is no saved game, or it cannot be read.</summary>
    public Game? Load() => SafeFile.Read(file, SavedGame.Read);

    /// <summary>Returns whether the game was saved.</summary>
    public bool Save(Game game) => SafeFile.Write(file, SavedGame.Write(game));
}
