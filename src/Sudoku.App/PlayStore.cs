using System.Text.Json;
using System.Text.Json.Serialization;
using Sudoku.Engine;
using Sudoku.Engine.Play;

namespace Sudoku.App;

/// <summary>Remembers how the player likes to play, and the games they have finished.</summary>
public sealed class PlayStore
{
    private const int FormatVersion = 1;
    private readonly string _settingsFile;
    private readonly string _statisticsFile;
    private readonly Dictionary<Level, Help> _help = [];

    public PlayStore(string folder)
    {
        _settingsFile = Path.Combine(folder, "play.json");
        _statisticsFile = Path.Combine(folder, "statistics.json");
        Statistics = SafeFile.Read(_statisticsFile, Statistics.Read) ?? new();
        if (SafeFile.Read(_settingsFile, ReadSettings) is not { } settings)
            return;
        Type = GameType.All.FirstOrDefault(t => t.Id == settings.Type) ?? GameType.Classic;
        foreach (var (level, help) in settings.Help)
            _help[level] = help;
    }

    public GameType Type { get; private set; } = GameType.Classic;
    public Statistics Statistics { get; }

    public Help HelpFor(Level level) => _help.GetValueOrDefault(level) ?? Help.For(level);

    public bool SetHelp(Level level, Help help)
    {
        _help[level] = help;
        return SaveSettings();
    }

    public bool SetType(GameType type)
    {
        Type = type;
        return SaveSettings();
    }

    public bool SaveStatistics() => SafeFile.Write(_statisticsFile, Statistics.Write());

    private bool SaveSettings() => SafeFile.Write(_settingsFile,
        JsonSerializer.Serialize(new PlaySettings(FormatVersion, Type.Id, _help), PlayJson.Default.PlaySettings));

    private static PlaySettings? ReadSettings(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, PlayJson.Default.PlaySettings) is { Version: FormatVersion } settings ? settings : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

internal sealed record PlaySettings(
    [property: JsonRequired] int Version,
    string? Type,
    [property: JsonRequired] Dictionary<Level, Help> Help);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(PlaySettings))]
internal sealed partial class PlayJson : JsonSerializerContext;
