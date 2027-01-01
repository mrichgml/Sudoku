namespace Sudoku.App;

internal static class SafeFile
{
    /// <summary>Writes beside the old file and then swaps, so a crash never leaves half a file. Returns whether it worked.</summary>
    public static bool Write(string file, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            var fresh = file + ".new";
            File.WriteAllText(fresh, text);
            File.Move(fresh, file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
