using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Media;

namespace Sudoku.App.Themes;

/// <summary>The five colours a player chooses. <see cref="Palette"/> works out every other shade.</summary>
/// <param name="Id">A fixed name for built-in themes, or a random one for the player's own.</param>
public sealed record Theme(string Id, string Name, Color Background, Color Board, Color Accent, Color Given, Color Entered)
{
    public const int LongestName = 40;

    public static IReadOnlyList<Theme> BuiltIn { get; } =
    [
        Create("light", "Light", "#F3F4F8", "#FFFFFF", "#4653C9", "#1B2033", "#4653C9"),
        Create("dark", "Dark", "#12141C", "#1C1F2B", "#A3ADFF", "#ECEEF6", "#A3ADFF"),
        Create("paper", "Paper", "#EFE6D5", "#FBF6EA", "#9A4A1F", "#3A2A1C", "#9A4A1F"),
        Create("forest", "Forest", "#0F1F1A", "#17302A", "#7FD6A8", "#EAF5EE", "#8FE0B5"),
        Create("high-contrast", "High contrast", "#000000", "#000000", "#FFD500", "#FFFFFF", "#FFD500"),
        // Blue and orange stay distinct with every common kind of colour blindness.
        Create("colour-blind", "Colour-blind friendly", "#EEF2F5", "#FFFFFF", "#B35A00", "#111111", "#005A9C"),
    ];

    public bool IsBuiltIn => BuiltIn.Any(t => t.Id == Id);

    public static string NewId() => Guid.NewGuid().ToString("N");

    private static Theme Create(string id, string name, string background, string board, string accent, string given, string entered) =>
        new(id, name, Color.Parse(background), Color.Parse(board), Color.Parse(accent), Color.Parse(given), Color.Parse(entered));
}

/// <summary>A theme as written in files: plain hex colours that are easy to read and share.</summary>
internal sealed record ThemeData(
    [property: JsonRequired] string Name,
    [property: JsonRequired] string Background,
    [property: JsonRequired] string Board,
    [property: JsonRequired] string Accent,
    [property: JsonRequired] string Given,
    [property: JsonRequired] string Entered,
    string? Id = null)
{
    public static ThemeData From(Theme t, bool withId) =>
        new(t.Name, Hex(t.Background), Hex(t.Board), Hex(t.Accent), Hex(t.Given), Hex(t.Entered), withId ? t.Id : null);

    /// <summary>Returns null when a colour or the name makes no sense.</summary>
    public Theme? ToTheme()
    {
        var name = Name.Trim();
        if (name.Length is 0 or > Theme.LongestName
            || Parse(Background) is not { } background || Parse(Board) is not { } board || Parse(Accent) is not { } accent
            || Parse(Given) is not { } given || Parse(Entered) is not { } entered)
            return null;
        return new(string.IsNullOrEmpty(Id) ? Theme.NewId() : Id, name, background, board, accent, given, entered);
    }

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Color? Parse(string text) => text.Length == 7 && text[0] == '#' && Color.TryParse(text, out var c) ? c : null;
}

/// <summary>Turns one theme into the text of a shareable file and back.</summary>
public static class ThemeFile
{
    public const string Extension = ".sudokutheme";

    public static string Write(Theme theme) => JsonSerializer.Serialize(ThemeData.From(theme, withId: false), ThemeJson.Default.ThemeData);

    /// <summary>Returns null when the text is not a theme. The result always has a new id.</summary>
    public static Theme? Read(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, ThemeJson.Default.ThemeData)?.ToTheme() is { } theme ? theme with { Id = Theme.NewId() } : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ThemeData))]
[JsonSerializable(typeof(SettingsData))]
internal sealed partial class ThemeJson : JsonSerializerContext;
