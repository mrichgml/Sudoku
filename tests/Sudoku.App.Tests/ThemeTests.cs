using Avalonia.Media;
using Sudoku.App.Themes;

namespace Sudoku.App.Tests;

public class ThemeTests
{
    private static readonly Theme Light = Theme.BuiltIn[0];

    public static TheoryData<string> BuiltIn() => [.. Theme.BuiltIn.Select(t => t.Id)];

    [Theory]
    [InlineData("#000000", "#FFFFFF", 21)]
    [InlineData("#777777", "#FFFFFF", 4.48)] // A well-known near miss for the 4.5 rule.
    [InlineData("#FF0000", "#FFFFFF", 4.0)]
    public void Contrast_matches_known_values(string a, string b, double expected) =>
        Assert.Equal(expected, Palette.Contrast(Color.Parse(a), Color.Parse(b)), 0.01);

    [Theory]
    [MemberData(nameof(BuiltIn))]
    public void Built_in_themes_are_readable_everywhere(string id)
    {
        var theme = Theme.BuiltIn.Single(t => t.Id == id);
        Assert.Empty(Readability.Check(theme));
        AssertDerivedShadesAreReadable(new Palette(theme));
    }

    [Fact]
    public void Shades_the_app_works_out_are_readable_for_any_colours()
    {
        var random = new Random(1);
        Color Any() => Color.FromRgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        for (var i = 0; i < 300; i++)
        {
            var theme = new Theme("x", "x", Any(), Any(), Any(), Any(), Any());
            var palette = new Palette(theme);
            Assert.True(Palette.Contrast(palette.Colors["PageInkBrush"], theme.Background) >= 4.5);
            Assert.True(Palette.Contrast(palette.Colors["PageQuietBrush"], theme.Background) >= 4.5);
            Assert.True(Palette.Contrast(palette.Colors["InkBrush"], theme.Board) >= 4.5);
            Assert.True(Palette.Contrast(palette.Colors["OnAccentBrush"], theme.Accent) >= 4.5);
            Assert.True(Palette.Contrast(palette.StrongLine, theme.Board) >= 3);

            // Taking every suggestion leaves nothing to fix, unless the board itself is the trouble.
            foreach (var problem in Readability.Check(theme))
                if (problem.Suggestion is { } shade)
                    Assert.DoesNotContain(Readability.Check(Readability.With(theme, problem.Colour, shade)), p => p.Colour == problem.Colour);
        }
    }

    [Fact]
    public void Pale_digits_on_white_are_caught_and_fixed_with_the_nearest_shade()
    {
        var pale = Light with { Entered = Color.Parse("#9FC5FF") };
        var problem = Assert.Single(Readability.Check(pale));
        Assert.Equal(ThemeColour.Entered, problem.Colour);

        var suggestion = problem.Suggestion!.Value;
        Assert.Equal(pale.Entered.ToHsl().H, suggestion.ToHsl().H, 3.0);
        Assert.Empty(Readability.Check(pale with { Entered = suggestion }));
        // One step back towards the original must fail, or a nearer shade was missed.
        var nearer = Palette.WithLightness(suggestion, suggestion.ToHsl().L + 0.02);
        Assert.NotEmpty(Readability.Check(pale with { Entered = nearer }));
    }

    [Fact]
    public void Theme_files_round_trip_with_a_new_id()
    {
        var copy = ThemeFile.Read(ThemeFile.Write(Light))!;
        Assert.NotEqual(Light.Id, copy.Id);
        Assert.Equal(Light, copy with { Id = Light.Id });
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"name":"x","background":"red","board":"#FFFFFF","accent":"#000000","given":"#000000","entered":"#000000"}""")]
    [InlineData("""{"name":" ","background":"#FFFFFF","board":"#FFFFFF","accent":"#000000","given":"#000000","entered":"#000000"}""")]
    public void Other_files_are_not_themes(string text) => Assert.Null(ThemeFile.Read(text));

    private static void AssertDerivedShadesAreReadable(Palette palette)
    {
        foreach (var shade in new[] { palette.Theme.Board, palette.Peer, palette.SameDigit, palette.Selected })
        {
            Assert.True(Palette.Contrast(palette.Error, shade) >= 4.5);
            Assert.True(Palette.Contrast(palette.Colors["QuietBrush"], shade) >= 4.5);
        }
    }
}
