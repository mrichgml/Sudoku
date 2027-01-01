using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;

namespace Sudoku.App.Themes;

internal sealed record SettingsData(
    [property: JsonRequired] int Version,
    string? Theme,
    bool Animations,
    [property: JsonRequired] ThemeData[] Themes);

/// <summary>Remembers the player's themes and choice, and colours the whole app with it.</summary>
public sealed class ThemeManager
{
    private const int FormatVersion = 1;
    private readonly Application _app;
    private readonly string _file;
    private readonly List<Theme> _own = [];
    private string? _chosen;

    public ThemeManager(Application app, string file)
    {
        ArgumentNullException.ThrowIfNull(app);
        _app = app;
        _file = file;
        Load();
        if (app.PlatformSettings is { } platform)
            platform.ColorValuesChanged += (_, _) =>
            {
                if (MatchesSystem)
                    Apply();
            };
        Apply();
    }

    public static string DefaultFile => Path.Combine(Path.GetDirectoryName(GameStore.DefaultFile)!, "settings.json");

    public IEnumerable<Theme> All => Theme.BuiltIn.Concat(_own);

    /// <summary>Whether the app follows the light or dark setting of the computer.</summary>
    public bool MatchesSystem => _chosen is null;

    public Theme Current => All.FirstOrDefault(t => t.Id == _chosen) ?? SystemTheme;

    public bool Animations { get; private set; } = true;

    /// <summary>False when the last change could not be written to disk.</summary>
    public bool IsSaved { get; private set; } = true;

    private Theme SystemTheme =>
        Theme.BuiltIn[_app.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark ? 1 : 0];

    /// <summary>Uses a theme from now on. Null follows the computer's setting.</summary>
    public void Choose(string? id)
    {
        _chosen = id;
        Apply();
        Save();
    }

    public void SetAnimations(bool on)
    {
        Animations = on;
        Save();
    }

    /// <summary>Adds the player's theme, or replaces the one with the same id, and uses it.</summary>
    public void Keep(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        if (theme.IsBuiltIn)
            throw new ArgumentException("Built-in themes cannot be changed.", nameof(theme));
        var at = _own.FindIndex(t => t.Id == theme.Id);
        if (at < 0)
            _own.Add(theme);
        else
            _own[at] = theme;
        Choose(theme.Id);
    }

    public void Delete(string id)
    {
        _own.RemoveAll(t => t.Id == id);
        Choose(_chosen == id ? null : _chosen);
    }

    private void Apply()
    {
        var palette = new Palette(Current);
        foreach (var (key, colour) in palette.Colors)
            _app.Resources[key] = new SolidColorBrush(colour);
        _app.RequestedThemeVariant = palette.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_file))
                return;
            var data = JsonSerializer.Deserialize(File.ReadAllText(_file), ThemeJson.Default.SettingsData);
            if (data is not { Version: FormatVersion })
                return;
            foreach (var theme in data.Themes.Select(t => t?.ToTheme()).OfType<Theme>())
                if (All.All(t => t.Id != theme.Id))
                    _own.Add(theme);
            _chosen = All.Any(t => t.Id == data.Theme) ? data.Theme : null;
            Animations = data.Animations;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Keep a copy, because the next change would replace the file.
            try { File.Copy(_file, _file + ".unreadable", overwrite: true); }
            catch (Exception again) when (again is IOException or UnauthorizedAccessException) { }
        }
    }

    private void Save() => IsSaved = SafeFile.Write(_file, JsonSerializer.Serialize(
        new SettingsData(FormatVersion, _chosen, Animations, [.. _own.Select(t => ThemeData.From(t, withId: true))]), ThemeJson.Default.SettingsData));
}
