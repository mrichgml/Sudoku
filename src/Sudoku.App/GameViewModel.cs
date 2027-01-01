using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sudoku.App.Themes;
using Sudoku.Engine;
using Sudoku.Engine.Generation;
using Sudoku.Engine.Play;
using Sudoku.Engine.Solving;

namespace Sudoku.App;

/// <summary>A game type in the new-game card.</summary>
public sealed record TypeChoice(GameType Type, bool IsChosen)
{
    public string Label => IsChosen ? $"{Type.Name}, chosen" : Type.Name;
}

/// <summary>A number button and how many of its digit are left to place.</summary>
/// <param name="IsDone">Whether all of this digit is on the board, with none that the player can see is wrong.</param>
public sealed record DigitKey(int Digit, int Remaining, bool IsDone)
{
    public string Count => IsDone ? "✓" : $"{Remaining}";
    public string Label => IsDone ? $"{Digit}, all placed" : $"{Digit}, {Remaining} left";
}

public sealed partial class GameViewModel : ObservableObject
{
    private readonly GameStore _store;
    private readonly PlayStore _play;
    private readonly TimeProvider _clock;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(0.25) };
    private readonly Stopwatch _watch = new();
    private TimeSpan _elapsedBefore;
    private Game? _gameBeforeEntry;
    private string _ownLevel = "";

    public GameViewModel(GameStore store, PlayStore play, ThemeManager themes, TimeProvider? clock = null)
    {
        _play = play;
        _clock = clock ?? TimeProvider.System;
        ChosenType = play.Type;
        Themes = new(themes);
        _store = store;
        _tick.Tick += (_, _) => UpdateTime();
        _tick.Start();
        if (store.Load() is { IsSolved: false } game)
            Show(game);
        else
            ChooseNew();
    }

    public ThemesViewModel Themes { get; }

    /// <summary>The kind of puzzle that the next new game will be.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Types), nameof(Levels), nameof(CanEnterOwn), nameof(EnterOwnText))]
    public partial GameType ChosenType { get; private set; }

    public IReadOnlyList<TypeChoice> Types => [.. GameType.All.Select(t => new TypeChoice(t, t == ChosenType))];
    public IReadOnlyList<Level> Levels => ChosenType.Levels;
    public bool CanEnterOwn => OwnPuzzle.Supports(ChosenType);
    public string EnterOwnText => $"Enter your own {ChosenType.Name} puzzle";

    /// <summary>Whether the board is being used to type in a puzzle, rather than to play.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(ShowMistakes))]
    public partial bool IsEntering { get; private set; }

    /// <summary>How to type in a puzzle, or what is wrong with it.</summary>
    [ObservableProperty]
    public partial string EntryText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(CanCancel), nameof(ChooseText), nameof(PadColumns),
        nameof(ShowMistakes), nameof(FillNotes), nameof(AllowHints))]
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
    [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(IsCovered))]
    public partial bool IsShowingStatistics { get; private set; }

    /// <summary>The hint on show, or null.</summary>
    [ObservableProperty]
    public partial HintView? Hint { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCancel), nameof(IsPlaying))]
    public partial bool IsGenerating { get; private set; }

    [ObservableProperty]
    public partial string TimeText { get; private set; } = "0:00";

    [ObservableProperty]
    public partial bool SaveFailed { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<DigitKey> Digits { get; private set; } = [];

    public string Title => Game is null ? "Sudoku"
        : IsEntering ? $"Your own {Game.Type.Name} puzzle"
        : Game.IsOwn ? $"Your own {Game.Type.Name} · {_ownLevel}"
        : Game.Daily is { } day ? $"Daily puzzle, {day:d MMM} · {Game.Puzzle.Level}"
        : $"{Game.Type.Name} · {Game.Puzzle.Level}";

    public int PadColumns => Game?.Type.Size == 4 ? 2 : 3;
    public DateOnly Today => DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
    public bool IsDailySolved => _play.Statistics.HasSolvedDaily(Today);
    public string DailyText => IsDailySolved ? "Today's puzzle is solved" : $"Today's puzzle · {PuzzleGenerator.DailyLevel(Today)}";
    public StatisticsView Statistics => new(_play.Statistics, Today);
    public bool IsPlaying => Game is not null && !IsPaused && !IsCovered && !(IsEntering && IsGenerating);
    public bool IsBoardHidden => IsPaused || IsChoosing;
    public bool CanCancel => Game is not null && !IsGenerating;

    /// <summary>Whether a card is in front of the board and buttons.</summary>
    public bool IsCovered => IsChoosing || IsSolved || IsShowingThemes || IsShowingStatistics;
    public string ChooseText => Game is null || IsSolved ? "Play the daily puzzle, or choose your own." : "Play the daily puzzle, or choose your own. This replaces your current game.";
    public string PauseLabel => IsPaused ? "Resume" : "Pause";

    private Help Help => Game is null ? Help.For(Level.Easy) : _play.HelpFor(Game.Puzzle.Level);

    public bool ShowMistakes { get => !IsEntering && Help.ShowMistakes; set => ChangeHelp(Help with { ShowMistakes = value }); }

    public bool AllowHints { get => Help.Hints; set => ChangeHelp(Help with { Hints = value }); }

    public bool FillNotes
    {
        get => Help.FillNotes;
        set
        {
            if (ChangeHelp(Help with { FillNotes = value }) && value && IsPlaying)
                Changed(Game!.FillNotes());
        }
    }

    /// <summary>Help is remembered for each level, so a change applies to this game and later ones.</summary>
    private bool ChangeHelp(Help help)
    {
        if (Game is null || help == Help)
            return false;
        SaveFailed = !_play.SetHelp(Game.Puzzle.Level, help);
        if (!help.Hints)
            Hint = null;
        OnPropertyChanged(nameof(ShowMistakes));
        OnPropertyChanged(nameof(FillNotes));
        OnPropertyChanged(nameof(AllowHints));
        ShowDigits();
        OnPropertyChanged(nameof(CellDescription));
        RunClock();
        return true;
    }

    /// <summary>What a screen reader says about the selected cell.</summary>
    public string CellDescription
    {
        get
        {
            if (Game is null)
                return "Sudoku board";
            var place = $"Row {Game.Type.RowOf(SelectedCell) + 1}, column {Game.Type.ColumnOf(SelectedCell) + 1}";
            if (Game.Type.CageOf(SelectedCell) is { } cage)
                place += $", in a cage of {cage.Cells.Count} that makes {cage.Sum}";
            if (Game.Values[SelectedCell] is not 0 and var digit)
                return $"{place}, {digit}{(Game.IsGiven(SelectedCell) ? ", given" : "")}{(Game.IsConflict(SelectedCell) ? ", breaks a rule" : ShowMistakes && Game.IsMistake(SelectedCell) ? ", wrong" : "")}";
            var notes = Enumerable.Range(1, Game.Type.Size).Where(d => Game.HasNote(SelectedCell, d)).ToArray();
            return notes.Length == 0 ? $"{place}, empty" : $"{place}, notes {string.Join(", ", notes)}";
        }
    }

    [RelayCommand]
    private void EnterDigit(int digit)
    {
        if (!IsPlaying || digit < 1 || digit > Game!.Type.Size)
            return;
        if (IsEntering)
        {
            // Move on after each digit, so a whole grid can be typed in one go.
            if (Game.Values[SelectedCell] != digit)
                Changed(Game.Enter(SelectedCell, digit));
            SelectNext();
            return;
        }
        Changed(NotesMode ? Game.ToggleNote(SelectedCell, digit) : Game.Enter(SelectedCell, digit));
    }

    [RelayCommand(CanExecute = nameof(IsPlaying))]
    private void Erase() => Changed(Game!.Erase(SelectedCell));

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Changed(Game!.Undo());

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Changed(Game!.Redo());

    [RelayCommand(CanExecute = nameof(CanHint))]
    private void GiveHint()
    {
        if (Hint is not null)
            return;
        var hint = HintProvider.Next(Game!.Puzzle, Game.Values);
        Game.Hints++;
        Hint = HintView.For(Game.Type, hint);
        ShowHintTarget();
        Save();
    }

    /// <summary>Moves on to the next reason, or writes in the digit at the end.</summary>
    [RelayCommand]
    private void HintNext()
    {
        if (!IsPlaying || Hint is null)
            return;
        if (Hint.Next() is { } next)
        {
            Hint = next;
            ShowHintTarget();
        }
        else if (Hint.Placement is { } move)
            Changed(Game!.Enter(move.Cell, move.Digit));
        else
            Hint = null;
    }

    [RelayCommand]
    private void CloseHint() => Hint = null;

    private void ShowHintTarget()
    {
        if (Hint?.Placement is { } move)
            SelectedCell = move.Cell;
    }

    private bool CanHint => IsPlaying && !IsEntering && AllowHints;
    private bool CanUndo => IsPlaying && Game!.CanUndo;
    private bool CanRedo => IsPlaying && Game!.CanRedo;

    [RelayCommand(CanExecute = nameof(CanTogglePause))]
    private void TogglePause()
    {
        IsPaused = !IsPaused;
        RunClock();
        Save();
    }

    private bool CanTogglePause => Game is not null && !IsCovered && !IsEntering;

    /// <summary>Stops the clock when the player cannot see the board.</summary>
    public void Pause()
    {
        if (IsPlaying && !IsEntering)
            TogglePause();
    }

    [RelayCommand]
    private void ChooseNew()
    {
        OnPropertyChanged(nameof(IsDailySolved));
        OnPropertyChanged(nameof(DailyText));
        IsChoosing = true;
        RunClock();
    }

    [RelayCommand]
    private void ShowThemes()
    {
        IsShowingThemes = true;
        RunClock();
    }

    [RelayCommand]
    private void ShowStatistics()
    {
        OnPropertyChanged(nameof(Statistics));
        IsShowingStatistics = true;
        RunClock();
    }

    [RelayCommand]
    private void CloseStatistics()
    {
        IsShowingStatistics = false;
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
    private void ChooseType(GameType type)
    {
        ChosenType = type;
        _play.SetType(type);
    }

    [RelayCommand]
    private Task StartAsync(Level level)
    {
        var type = ChosenType;
        var seed = (ulong)Random.Shared.NextInt64();
        return BeginAsync(() => new(PuzzleGenerator.Generate(type, level, seed)));
    }

    [RelayCommand]
    private Task StartDailyAsync()
    {
        var today = Today;
        if (Game is { IsSolved: false } && Game.Daily == today)
        {
            CancelNew(); // Already playing it, so carry on.
            return Task.CompletedTask;
        }
        return IsDailySolved ? Task.CompletedTask : BeginAsync(() => new(PuzzleGenerator.Daily(today)) { Daily = today });
    }

    [RelayCommand]
    private void EnterOwn()
    {
        if (!CanEnterOwn || IsGenerating)
            return;
        UpdateTime(); // Keeps the time of the game to go back to.
        _gameBeforeEntry = Game;
        IsEntering = true;
        EntryText = "Type the digits row by row. Press 0 to skip a cell. You can also paste a puzzle as text.";
        Show(OwnPuzzle.Blank(ChosenType));
    }

    /// <summary>Leaves a cell empty and moves on, while typing in a puzzle.</summary>
    public void SkipCell()
    {
        if (!IsPlaying || !IsEntering)
            return;
        Changed(Game!.Erase(SelectedCell));
        SelectNext();
    }

    private void SelectNext() => SelectedCell = (SelectedCell + 1) % Game!.Type.CellCount;

    public void PasteOwn(string? text)
    {
        if (!IsPlaying || !IsEntering)
            return;
        if (OwnPuzzle.Read(Game!.Type, text ?? "") is not { } cells)
        {
            EntryText = $"That text is not a {Game.Type.Name} puzzle. It needs {Game.Type.CellCount} characters: a digit for each filled cell, and a full stop or 0 for each empty one.";
            return;
        }
        Changed(Game.EnterAll(cells));
        EntryText = "Pasted. Check it against the original, then play.";
    }

    [RelayCommand]
    private async Task PlayOwnAsync()
    {
        if (!IsPlaying || !IsEntering)
            return;
        var (type, cells) = (Game!.Type, Game.Values.ToArray());
        IsGenerating = true;
        try
        {
            var (game, problem) = await Task.Run(() => OwnPuzzle.Check(type, cells));
            if (game is null)
            {
                EntryText = problem!;
                return;
            }
            if (_play.HelpFor(game.Puzzle.Level).FillNotes)
                game.FillNotes();
            _gameBeforeEntry = null;
            IsEntering = false;
            Show(game);
            Save();
        }
        finally
        {
            IsGenerating = false;
            RunClock();
        }
    }

    /// <summary>Goes back to the new-game card, with the earlier game still there.</summary>
    [RelayCommand]
    private void CancelOwn()
    {
        if (!IsEntering || IsGenerating)
            return;
        IsEntering = false;
        if (_gameBeforeEntry is { } game)
            Show(game);
        else
            Game = null;
        _gameBeforeEntry = null;
        ChooseNew();
    }

    private async Task BeginAsync(Func<Game> make)
    {
        if (IsGenerating)
            return;
        IsGenerating = true;
        try
        {
            var game = await Task.Run(make);
            if (_play.HelpFor(game.Puzzle.Level).FillNotes)
                game.FillNotes();
            Show(game);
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
        if (Game is null || IsEntering) // A puzzle being typed in must not replace the saved game.
            return;
        UpdateTime();
        SaveFailed = !_store.Save(Game);
    }

    internal void Show(Game game)
    {
        _watch.Reset();
        _elapsedBefore = game.Elapsed;
        Hint = null;
        _ownLevel = game.IsOwn && !IsEntering ? LogicSolver.Rate(game.Type, game.Puzzle.Givens)?.ToString() ?? "beyond Expert" : "";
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
        Hint = null;
        Refresh();
        Save();
        if (Game!.IsSolved && !Game.IsOwn)
        {
            _play.Statistics.Add(Game);
            SaveFailed |= !_play.SaveStatistics();
        }
    }

    private void Refresh()
    {
        IsSolved = Game!.IsSolved;
        ShowDigits();
        Revision++;
        OnPropertyChanged(nameof(CellDescription));
        RunClock();
    }

    /// <summary>
    /// A digit is not done while one of its cells is marked as wrong. A mistake that is not marked does not
    /// hold it back, because that would give the mistake away.
    /// </summary>
    private void ShowDigits()
    {
        var game = Game!;
        bool IsMarked(int cell) => game.IsConflict(cell) || (ShowMistakes && game.IsMistake(cell));
        Digits = [.. Enumerable.Range(1, game.Type.Size).Select(d => new DigitKey(d, game.Remaining(d), !IsEntering && game.Remaining(d) == 0
            && !Enumerable.Range(0, game.Type.CellCount).Any(c => game.Values[c] == d && IsMarked(c))))];
    }

    private void RunClock()
    {
        if (IsPlaying && !IsEntering)
            _watch.Start();
        else
            _watch.Stop();
        GiveHintCommand.NotifyCanExecuteChanged();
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
        TimeText = StatisticsView.Time(elapsed);
    }
}
