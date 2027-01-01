using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace Sudoku.App;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += (_, _) => Board.Focus();
        Themes.Closed += (_, _) =>
        {
            Model?.CloseThemes();
            Board.Focus();
        };
        Closing += (_, _) => Model?.Save();
    }

    private GameViewModel? Model => DataContext as GameViewModel;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && WindowState == WindowState.Minimized)
            Model?.Pause();
    }

    // Keys are handled here, not on the board, so they work whichever button was used last.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && Model is { } model)
            e.Handled = Handle(model, e);
    }

    private static bool Handle(GameViewModel model, KeyEventArgs e)
    {
        if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            var redo = e.Key == Key.Y || (e.Key == Key.Z && e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            if (!redo && e.Key != Key.Z)
                return false;
            var command = redo ? model.RedoCommand : model.UndoCommand;
            if (command.CanExecute(null))
                command.Execute(null);
            return true;
        }

        switch (e.Key)
        {
            case Key.Up: model.MoveSelection(-1, 0); return true;
            case Key.Down: model.MoveSelection(1, 0); return true;
            case Key.Left: model.MoveSelection(0, -1); return true;
            case Key.Right: model.MoveSelection(0, 1); return true;
            case Key.Escape when model.IsChoosing: model.CancelNewCommand.Execute(null); return true;
            case Key.Escape when model is { IsShowingThemes: true, Themes.IsEditing: true }: model.Themes.CancelEditCommand.Execute(null); return true;
            case Key.Escape when model.IsShowingThemes: model.CloseThemes(); return true;
            case Key.Escape when model.IsShowingStatistics: model.CloseStatisticsCommand.Execute(null); return true;
            case Key.Escape when model.Hint is not null: model.CloseHintCommand.Execute(null); return true;
            case Key.H when model.Hint is not null: model.HintNextCommand.Execute(null); return true;
            case Key.H when model.GiveHintCommand.CanExecute(null): model.GiveHintCommand.Execute(null); return true;
            case Key.N when model.IsPlaying: model.NotesMode = !model.NotesMode; return true;
            case Key.P when model.TogglePauseCommand.CanExecute(null): model.TogglePauseCommand.Execute(null); return true;
            case Key.Back or Key.Delete or Key.D0 or Key.NumPad0 when model.EraseCommand.CanExecute(null):
                model.EraseCommand.Execute(null);
                return true;
        }

        if (DigitOf(e) is not { } digit)
            return false;
        model.EnterDigitCommand.Execute(digit);
        return true;
    }

    private static int? DigitOf(KeyEventArgs e) => e.Key switch
    {
        >= Key.D1 and <= Key.D9 => e.Key - Key.D0,
        >= Key.NumPad1 and <= Key.NumPad9 => e.Key - Key.NumPad0,
        // Some layouts, such as French, type digits only with Shift, so fall back to the key's position.
        _ => e.PhysicalKey is >= PhysicalKey.Digit1 and <= PhysicalKey.Digit9 ? e.PhysicalKey - PhysicalKey.Digit1 + 1 : null,
    };
}
