using Avalonia.Media;

namespace Sudoku.App.Themes;

/// <summary>Every shade the app draws with, worked out from a theme's five colours.</summary>
public sealed class Palette
{
    /// <summary>The contrast that WCAG asks for between text and what is behind it.</summary>
    public const double TextContrast = 4.5;

    /// <summary>The contrast that WCAG asks for around lines and outlines that carry meaning.</summary>
    public const double ShapeContrast = 3;

    private readonly Color[] _cellShades;

    public Palette(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Theme = theme;
        var board = theme.Board;

        // Highlights fade towards the board colour when a strong one would make digits hard to read.
        Color Shade(double strongest, double weakest)
        {
            for (var amount = strongest; amount > weakest; amount -= 0.01)
            {
                var shade = Mix(board, theme.Accent, amount);
                if (Contrast(theme.Given, shade) >= TextContrast && Contrast(theme.Entered, shade) >= TextContrast
                    && Contrast(theme.Accent, shade) >= ShapeContrast)
                    return shade;
            }
            return Mix(board, theme.Accent, weakest);
        }

        Peer = Shade(0.08, 0.04);
        SameDigit = Shade(0.22, 0.10);
        Selected = Shade(0.32, 0.14);
        _cellShades = [board, Peer, SameDigit, Selected];

        Ink = InkOn(board);
        StrongLine = Readable(Mix(board, Ink, 0.5), ShapeContrast, board, Peer);
        Error = Readable(Color.Parse("#C62828"), TextContrast, _cellShades);

        var pageInk = InkOn(theme.Background);
        Colors = new Dictionary<string, Color>
        {
            ["PageBrush"] = theme.Background,
            ["PageInkBrush"] = pageInk,
            ["PageQuietBrush"] = Readable(Mix(theme.Background, pageInk, 0.65), TextContrast, theme.Background),
            ["SurfaceBrush"] = board,
            ["InkBrush"] = Ink,
            ["QuietBrush"] = Readable(Mix(board, Ink, 0.65), TextContrast, _cellShades),
            ["GivenBrush"] = theme.Given,
            ["EnteredBrush"] = theme.Entered,
            ["LineBrush"] = Mix(board, Ink, 0.18),
            ["StrongLineBrush"] = StrongLine,
            ["AccentBrush"] = theme.Accent,
            ["OnAccentBrush"] = BlackOrWhite(theme.Accent),
            ["PeerBrush"] = Peer,
            ["SameDigitBrush"] = SameDigit,
            ["SelectedBrush"] = Selected,
            ["ErrorBrush"] = Error,
            ["PageErrorBrush"] = Readable(Color.Parse("#C62828"), TextContrast, theme.Background),
            // Buttons need an edge when nothing else sets them apart from the page.
            ["ButtonEdgeBrush"] = Contrast(theme.Background, board) < 1.05 ? StrongLine : Avalonia.Media.Colors.Transparent,
            ["HoverBrush"] = Mix(board, Ink, 0.08),
        };
    }

    public Theme Theme { get; }
    public IReadOnlyDictionary<string, Color> Colors { get; }
    public bool IsDark => Luminance(Theme.Background) < 0.18;
    public Color Ink { get; }
    public Color Peer { get; }
    public Color SameDigit { get; }
    public Color Selected { get; }
    public Color StrongLine { get; }
    public Color Error { get; }

    /// <summary>The lowest contrast a digit of this colour has with any shade a cell can take.</summary>
    public double DigitContrast(Color digit) => _cellShades.Min(shade => Contrast(digit, shade));

    /// <summary>The contrast between the outline of the chosen cell and the shades on each side of it.</summary>
    public double OutlineContrast => _cellShades.Min(shade => Contrast(Theme.Accent, shade));

    /// <summary>The WCAG contrast ratio, from 1 (the same) to 21 (black and white).</summary>
    public static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>The same hue at a given lightness from 0 to 1.</summary>
    public static Color WithLightness(Color colour, double lightness)
    {
        var hsl = colour.ToHsl();
        return new HslColor(1, hsl.H, hsl.S, Math.Clamp(lightness, 0, 1)).ToRgb();
    }

    private static double Luminance(Color c)
    {
        static double Linear(byte channel)
        {
            var v = channel / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static Color Mix(Color from, Color to, double amount)
    {
        byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
        return Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
    }

    private static Color BlackOrWhite(Color behind) =>
        Contrast(Avalonia.Media.Colors.White, behind) >= Contrast(Avalonia.Media.Colors.Black, behind) ? Avalonia.Media.Colors.White : Avalonia.Media.Colors.Black;

    /// <summary>Near-black or near-white with a hint of the colour behind it, which looks softer than pure black.</summary>
    private static Color InkOn(Color behind) => Readable(Mix(BlackOrWhite(behind), behind, 0.08), 7, behind);

    /// <summary>Darkens or lightens a colour just enough to reach a contrast, or as far as it can go.</summary>
    private static Color Readable(Color colour, double contrast, params Color[] behind)
    {
        double Lowest(Color c) => behind.Min(b => Contrast(c, b));
        var start = colour.ToHsl().L;
        for (var step = 0.0; step <= 1; step += 0.01)
            foreach (var lightness in new[] { start - step, start + step })
                if (lightness is >= 0 and <= 1 && WithLightness(colour, lightness) is var c && Lowest(step == 0 ? colour : c) >= contrast)
                    return step == 0 ? colour : c;
        return Lowest(Avalonia.Media.Colors.White) >= Lowest(Avalonia.Media.Colors.Black) ? Avalonia.Media.Colors.White : Avalonia.Media.Colors.Black;
    }
}
