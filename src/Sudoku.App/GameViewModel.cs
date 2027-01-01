using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sudoku.App.Themes;
using Sudoku.Engine;
using Sudoku.Engine.Generation;
using Sudoku.Engine.Play;

namespace Sudoku.App;

/// <summary>A number button and how many of its digit are left to place.</summary>
public sealed record DigitKey(int Digit, int Remaining)
{
    public string Label => Remaining == 0 ? $"{Digit}, all placed" : $"{Digit}, {Remaining} left";
}

public sealed partial class GameViewModel : ObservableObject
{
    private readonly GameStore _store;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(0.25) };
    private readonly Stopwatch _watch = new();
    private TimeSpan _elapsedBefore;

    public GameViewModel(GameStore store, ThemeManager themes)
    {
        Themes = new(themes);
        _store = store;
        _tick.Tick += (_, _) => UpdateTime();
        _tick.Start();
        if (store.Load() is { IsSolved: false } game)
            Show(game);
        else
            IsChoosing = true;
    }

    public ThemesViewModel Themes { get; }

    public IReadOnlyList<Level> Levels => GameType.Classic.Levels;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(CanCancel), nameof(ChooseText))]
    public partial Game? Game { get; private set; }

    /// <summary>Goes up on every change, so the board knows to redraw.</summary>
    [ObservableProperty]
    public partial int Revision { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CellDescription))]
    public partial int SelectedCell { get; set; }

    [ObservableProperty]
    public partial bool NotesMode { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(IsBoardHidden), nameof(PauseLabel))]
    public partial bool IsPaused { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(IsBoardHidden), nameof(IsCovered))]
    public partial bool IsChoosing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(IsCovered), nameof(ChooseText))]
    public partial bool IsSolved { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(IsCovered))]
    public partial bool IsShowingThemes { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCancel))]
    public partial bool IsGenerating { get; private set; }

    [ObservableProperty]
    public partial string TimeText { get; private set; } = "0:00";

    [ObservableProperty]
    public partial bool SaveFailed { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<DigitKey> Digits { get; private set; } = [];

    public string Title => Game is null ? "Sudoku" : $"{Game.Type.Name} · {Game.Puzzle.Level}";
    public bool IsPlaying => Game is not null && !IsPaused && !IsCovered;
    public bool IsBoardHidden => IsPaused || IsChoosing;
    public bool CanCancel => Game is not null && !IsGenerating;

    /// <summary>Whether a card is in front of the board and buttons.</summary>
    public bool IsCovered => IsChoosing || IsSolved || IsShowingThemes;
    public string ChooseText => Game is null || IsSolved ? "Choose a level." : "Choose a level. This replaces your current game.";
    public string PauseLabel => IsPaused ? "Resume" : "Pause";

    /// <summary>What a screen reader says about the selected cell.</summary>
    public string CellDescription
    {
        get
        {
            if (Game is null)
                return "Sudoku board";
            var place = $"Row {Game.Type.RowOf(SelectedCell) + 1}, column {Game.Type.ColumnOf(SelectedCell) + 1}";
            if (Game.Values[SelectedCell] is not 0 and var digit)
                return $"{place}, {digit}{(Game.IsGiven(SelectedCell) ? ", given" : "")}{(Game.IsConflict(SelectedCell) ? ", repeated" : "")}";
            var notes = Enumerable.Range(1, Game.Type.Size).Where(d => Game.HasNote(SelectedCell, d)).ToArray();
            return notes.Length == 0 ? $"{place}, empty" : $"{place}, notes {string.Join(", ", notes)}";
        }
    }

    [RelayCommand]
    private void EnterDigit(int digit)
    {
        if (!IsPlaying || digit < 1 || digit > Game!.Type.Size)
            return;
        Changed(NotesMode ? Game.ToggleNote(SelectedCell, digit) : Game.Enter(SelectedCell, digit));
    }

    [RelayCommand(CanExecute = nameof(IsPlaying))]
    private void Erase() => Changed(Game!.Erase(SelectedCell));

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Changed(Game!.Undo());

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Changed(Game!.Redo());

    private bool CanUndo => IsPlaying && Game!.CanUndo;
    private bool CanRedo => IsPlaying && Game!.CanRedo;

    [RelayCommand(CanExecute = nameof(CanTogglePause))]
    private void TogglePause()
    {
        IsPaused = !IsPaused;
        RunClock();
        Save();
    }

    private bool CanTogglePause => Game is not null && !IsCovered;

    /// <summary>Stops the clock when the player cannot see the board.</summary>
    public void Pause()
    {
        if (IsPlaying)
            TogglePause();
    }

    [RelayCommand]
    private void ChooseNew()
    {
        IsChoosing = true;
        RunClock();
    }

    [RelayCommand]
    private void ShowThemes()
    {
        IsShowingThemes = true;
        RunClock();
    }

    public void CloseThemes()
    {
        IsShowingThemes = false;
        RunClock();
    }

    [RelayCommand]
    private void CancelNew()
    {
        if (!CanCancel)
            return;
        IsChoosing = false;
        RunClock();
    }

    [RelayCommand]
    private async Task StartAsync(Level level)
    {
        IsGenerating = true;
        try
        {
            var seed = (ulong)Random.Shared.NextInt64();
            Show(new Game(await Task.Run(() => PuzzleGenerator.Generate(GameType.Classic, level, seed))));
            Save();
        }
        finally
        {
            IsGenerating = false;
        }
    }

    public void MoveSelection(int rows, int columns)
    {
        if (!IsPlaying)
            return;
        var size = Game!.Type.Size;
        var row = (Game.Type.RowOf(SelectedCell) + rows + size) % size;
        var column = (Game.Type.ColumnOf(SelectedCell) + columns + size) % size;
        SelectedCell = row * size + column;
    }

    public void Save()
    {
        if (Game is null)
            return;
        UpdateTime();
        SaveFailed = !_store.Save(Game);
    }

    private void Show(Game game)
    {
        _watch.Reset();
        _elapsedBefore = game.Elapsed;
        Game = game;
        SelectedCell = Math.Max(0, game.Values.ToList().IndexOf(0));
        NotesMode = false;
        IsPaused = false;
        IsChoosing = false;
        Refresh();
        UpdateTime();
    }

    private void Changed(bool changed)
    {
        if (!changed)
            return;
        Refresh();
        Save();
    }

    private void Refresh()
    {
        IsSolved = Game!.IsSolved;
        Digits = [.. Enumerable.Range(1, Game.Type.Size).Select(d => new DigitKey(d, Game.Remaining(d)))];
        Revision++;
        OnPropertyChanged(nameof(CellDescription));
        RunClock();
    }

    private void RunClock()
    {
        if (IsPlaying)
            _watch.Start();
        else
            _watch.Stop();
        EraseCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        TogglePauseCommand.NotifyCanExecuteChanged();
    }

    private void UpdateTime()
    {
        if (Game is null)
            return;
        var elapsed = _elapsedBefore + _watch.Elapsed;
        Game.Elapsed = elapsed;
        TimeText = elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"
            : $"{elapsed.Minutes}:{elapsed.Seconds:00}";
    }
}
