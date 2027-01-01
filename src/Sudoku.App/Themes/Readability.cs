using Avalonia.Media;

namespace Sudoku.App.Themes;

public enum ThemeColour { Background, Board, Accent, Given, Entered }

/// <param name="Colour">Which choice is hard to see.</param>
/// <param name="Message">What is wrong, in plain words.</param>
/// <param name="Suggestion">The nearest shade that works, or null when no shade of this colour does.</param>
public sealed record ReadabilityProblem(ThemeColour Colour, string Message, Color? Suggestion);

/// <summary>Checks that a theme can be read, and finds the smallest change that fixes it.</summary>
public static class Readability
{
    public static IReadOnlyList<ReadabilityProblem> Check(Theme theme)
    {
        var problems = new List<ReadabilityProblem>();
        foreach (var (colour, message) in new[]
        {
            (ThemeColour.Given, "The starting digits are hard to read on the board."),
            (ThemeColour.Entered, "Your digits are hard to read on the board."),
            (ThemeColour.Accent, "The outline of the selected cell is hard to see."),
        })
            if (!Passes(theme, colour))
            {
                var fix = Nearest(theme, colour);
                problems.Add(new(colour, fix is null ? message + " Try a lighter or darker board." : message, fix));
            }
        return problems;
    }

    public static Color Get(Theme theme, ThemeColour colour) => colour switch
    {
        ThemeColour.Background => theme.Background,
        ThemeColour.Board => theme.Board,
        ThemeColour.Accent => theme.Accent,
        ThemeColour.Given => theme.Given,
        _ => theme.Entered,
    };

    public static Theme With(Theme theme, ThemeColour colour, Color value) => colour switch
    {
        ThemeColour.Background => theme with { Background = value },
        ThemeColour.Board => theme with { Board = value },
        ThemeColour.Accent => theme with { Accent = value },
        ThemeColour.Given => theme with { Given = value },
        _ => theme with { Entered = value },
    };

    private static bool Passes(Theme theme, ThemeColour colour)
    {
        var palette = new Palette(theme);
        return colour == ThemeColour.Accent
            ? palette.OutlineContrast >= Palette.ShapeContrast
            : palette.DigitContrast(Get(theme, colour)) >= Palette.TextContrast;
    }

    private static Color? Nearest(Theme theme, ThemeColour colour)
    {
        var current = Get(theme, colour);
        var start = current.ToHsl().L;
        for (var step = 0.01; step <= 1; step += 0.01)
            foreach (var lightness in new[] { start - step, start + step })
                if (lightness is >= 0 and <= 1 && Palette.WithLightness(current, lightness) is var shade && Passes(With(theme, colour, shade), colour))
                    return shade;
        return null;
    }
}
