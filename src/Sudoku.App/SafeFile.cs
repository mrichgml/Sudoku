namespace Sudoku.App;

internal static class SafeFile
{
    /// <summary>
    /// Reads a file, or returns null when it is missing or makes no sense. A file that makes no sense
    /// is copied first, because the next save would replace it.
    /// </summary>
    public static T? Read<T>(string file, Func<string, T?> parse) where T : class
    {
        try
        {
            if (!File.Exists(file))
                return null;
            var result = parse(File.ReadAllText(file));
            if (result is null)
                File.Copy(file, file + ".unreadable", overwrite: true);
            return result;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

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
