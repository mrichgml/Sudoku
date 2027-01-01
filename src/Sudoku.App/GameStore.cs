using Sudoku.Engine.Play;

namespace Sudoku.App;

/// <summary>Keeps the current game in one file, so it survives closing the app.</summary>
public sealed class GameStore(string file)
{
    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Sudoku", "game.json");

    /// <summary>Returns null when there is no saved game, or it cannot be read.</summary>
    public Game? Load()
    {
        try
        {
            if (!File.Exists(file))
                return null;
            var game = SavedGame.Read(File.ReadAllText(file));
            if (game is null)
                File.Copy(file, file + ".unreadable", overwrite: true); // The next save would replace it.
            return game;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Returns whether the game was saved.</summary>
    public bool Save(Game game)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            // Write beside the old save and then swap, so a crash never leaves half a file.
            var fresh = file + ".new";
            File.WriteAllText(fresh, SavedGame.Write(game));
            File.Move(fresh, file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
