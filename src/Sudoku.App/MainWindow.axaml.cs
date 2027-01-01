using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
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
        if (e.Handled || Model is not { } model)
            return;
        if (model.IsEntering && e.Key == Key.V && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            e.Handled = true;
            Paste(this, e);
            return;
        }
        e.Handled = Handle(model, e);
    }

    private async void Paste(object? sender, RoutedEventArgs e)
    {
        string? text = null;
        try
        {
            if (Clipboard is not null)
                text = await Clipboard.TryGetTextAsync();
        }
        catch (Exception error) when (error is TimeoutException or InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            // Another program is holding the clipboard. The message about unreadable text covers this.
        }
        Model?.PasteOwn(text);
        Board.Focus();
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
            case Key.Space or Key.D0 or Key.NumPad0 or Key.OemPeriod or Key.Decimal when model is { IsEntering: true, IsPlaying: true }: model.SkipCell(); return true;
            case Key.Escape when model is { IsEntering: true, IsCovered: false }: model.CancelOwnCommand.Execute(null); return true;
            case Key.Escape when model.IsChoosing: model.CancelNewCommand.Execute(null); return true;
            case Key.Escape when model is { IsShowingThemes: true, Themes.IsEditing: true }: model.Themes.CancelEditCommand.Execute(null); return true;
            case Key.Escape when model.IsShowingThemes: model.CloseThemes(); return true;
            case Key.Escape when model.IsShowingStatistics: model.CloseStatisticsCommand.Execute(null); return true;
            case Key.Escape when model.Hint is not null: model.CloseHintCommand.Execute(null); return true;
            case Key.H when model.Hint is not null: model.HintNextCommand.Execute(null); return true;
            case Key.H when model.GiveHintCommand.CanExecute(null): model.GiveHintCommand.Execute(null); return true;
            case Key.N when model is { IsPlaying: true, IsEntering: false }: model.NotesMode = !model.NotesMode; return true;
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
