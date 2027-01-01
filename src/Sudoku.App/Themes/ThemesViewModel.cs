using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sudoku.Engine;
using Sudoku.Engine.Generation;
using Sudoku.Engine.Play;

namespace Sudoku.App.Themes;

/// <summary>One line in the list of themes. A null theme means "match my computer".</summary>
public sealed record ThemeChoice(Theme? Theme, Theme Shown, bool IsChosen)
{
    public string Name => Theme?.Name ?? "Match my computer";
    public IBrush Board => new SolidColorBrush(Shown.Board);
    public IBrush Given => new SolidColorBrush(Shown.Given);
    public IBrush Entered => new SolidColorBrush(Shown.Entered);
    public IBrush Edge => new SolidColorBrush(new Palette(Shown).StrongLine);
    public string Label => IsChosen ? $"{Name}, in use" : Name;
}

/// <summary>One colour being edited.</summary>
public sealed partial class ColourField(ThemeColour colour, string name, Color value, Action changed) : ObservableObject
{
    public ThemeColour Colour => colour;
    public string Name => name;

    [ObservableProperty]
    public partial Color Value { get; set; } = value;

    partial void OnValueChanged(Color value) => changed();
}

public sealed partial class ThemesViewModel : ObservableObject
{
    private readonly ThemeManager _manager;
    private Theme? _editing;

    public ThemesViewModel(ThemeManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        _manager = manager;
        Animations = manager.Animations;
        Refresh();
    }

    /// <summary>A half-played board that shows every kind of cell.</summary>
    public Game Sample { get; } = MakeSample();
    public int SampleCell { get; set; } = 4;

    [ObservableProperty]
    public partial IReadOnlyList<ThemeChoice> Choices { get; private set; } = [];

    [ObservableProperty]
    public partial ResourceDictionary Preview { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    public partial IReadOnlyList<ColourField> Fields { get; private set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveLabel))]
    public partial IReadOnlyList<ReadabilityProblem> Problems { get; private set; } = [];

    [ObservableProperty]
    public partial bool Animations { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteLabel))]
    public partial bool IsConfirmingDelete { get; private set; }

    /// <summary>News about a file or a failed save, or empty.</summary>
    [ObservableProperty]
    public partial string Message { get; set; } = "";

    public bool IsEditing => Fields.Count > 0;
    public bool IsOwn => !_manager.Current.IsBuiltIn;
    public string CurrentName => _manager.Current.Name;
    public Theme Current => _manager.Current;
    public string SaveLabel => Problems.Count == 0 ? "Save" : "Save anyway";
    public string DeleteLabel => IsConfirmingDelete ? "Delete for good?" : "Delete";

    partial void OnAnimationsChanged(bool value)
    {
        if (value != _manager.Animations)
            _manager.SetAnimations(value);
    }

    [RelayCommand]
    private void Choose(ThemeChoice choice)
    {
        _manager.Choose(choice.Theme?.Id);
        Refresh();
    }

    [RelayCommand]
    private void Copy()
    {
        const string Suffix = " copy";
        var name = Current.Name;
        name = name[..Math.Min(name.Length, Theme.LongestName - Suffix.Length)] + Suffix;
        Edit(Current with { Id = Theme.NewId(), Name = name });
    }

    [RelayCommand]
    private void EditCurrent()
    {
        if (IsOwn)
            Edit(Current);
    }

    /// <summary>Opens a theme in the editor without keeping it yet, so the readability check is seen first.</summary>
    public void Edit(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _editing = theme;
        Name = theme.Name;
        Message = "";
        IsConfirmingDelete = false;
        Fields =
        [
            new(ThemeColour.Background, "Background", theme.Background, ShowEdited),
            new(ThemeColour.Board, "Board", theme.Board, ShowEdited),
            new(ThemeColour.Accent, "Accent", theme.Accent, ShowEdited),
            new(ThemeColour.Given, "Starting digits", theme.Given, ShowEdited),
            new(ThemeColour.Entered, "Your digits", theme.Entered, ShowEdited),
        ];
        ShowEdited();
    }

    [RelayCommand]
    private void Fix(ReadabilityProblem problem)
    {
        if (problem.Suggestion is { } shade)
            Fields.First(f => f.Colour == problem.Colour).Value = shade;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        _manager.Keep(Edited() with { Name = Name.Trim() });
        CloseEditor();
    }

    private bool CanSave => Name.Trim().Length is > 0 and <= Theme.LongestName;

    [RelayCommand]
    private void CancelEdit() => CloseEditor();

    [RelayCommand]
    private void Delete()
    {
        if (!IsOwn)
            return;
        if (!IsConfirmingDelete)
        {
            IsConfirmingDelete = true;
            return;
        }
        _manager.Delete(Current.Id);
        Refresh();
    }

    private void CloseEditor()
    {
        _editing = null;
        Fields = [];
        Problems = [];
        Refresh();
    }

    private Theme Edited() => Fields.Aggregate(_editing!, (theme, field) => Readability.With(theme, field.Colour, field.Value));

    private void ShowEdited()
    {
        var theme = Edited();
        Problems = Readability.Check(theme);
        Show(theme);
    }

    private void Refresh()
    {
        IsConfirmingDelete = false;
        Message = _manager.IsSaved ? "" : "Your theme could not be saved. Check the free space on your disk.";
        Choices =
        [
            new(null, _manager.MatchesSystem ? Current : Theme.BuiltIn[0], _manager.MatchesSystem),
            .. _manager.All.Select(t => new ThemeChoice(t, t, !_manager.MatchesSystem && t.Id == Current.Id)),
        ];
        OnPropertyChanged(nameof(IsOwn));
        OnPropertyChanged(nameof(CurrentName));
        Show(Current);
    }

    private void Show(Theme theme)
    {
        var brushes = new ResourceDictionary();
        foreach (var (key, colour) in new Palette(theme).Colors)
            brushes[key] = new SolidColorBrush(colour);
        Preview = brushes;
    }

    private static Game MakeSample()
    {
        var puzzle = PuzzleGenerator.Generate(GameType.Classic, Level.Medium, 7);
        var game = new Game(puzzle);
        var empty = Enumerable.Range(0, 81).Where(c => puzzle.Givens[c] == 0).ToArray();
        foreach (var cell in empty.Take(9))
            game.Enter(cell, puzzle.Solution[cell]);
        foreach (var cell in empty.Skip(12).Take(10))
            foreach (var digit in new[] { puzzle.Solution[cell], cell % 9 + 1 }.Distinct())
                game.ToggleNote(cell, digit);
        game.Enter(empty[10], puzzle.Givens[puzzle.Type.PeersOf(empty[10]).ToArray().First(c => puzzle.Givens[c] != 0)]);
        return game;
    }
}
