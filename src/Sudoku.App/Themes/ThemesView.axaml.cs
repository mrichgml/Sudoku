using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Sudoku.App.Themes;

public sealed partial class ThemesView : UserControl
{
    private static readonly FilePickerFileType FileType = new("Sudoku theme") { Patterns = ["*" + ThemeFile.Extension] };
    private ThemesViewModel? _model;

    public ThemesView() => InitializeComponent();

    /// <summary>Raised when the player is done here.</summary>
    public event EventHandler? Closed;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_model is not null)
            _model.PropertyChanged -= OnModelChanged;
        _model = DataContext as ThemesViewModel;
        if (_model is null)
            return;
        _model.PropertyChanged += OnModelChanged;
        PreviewScope.Resources = _model.Preview;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ThemesViewModel.Preview))
            PreviewScope.Resources = _model!.Preview;
    }

    private void Close(object? sender, RoutedEventArgs e) => Closed?.Invoke(this, EventArgs.Empty);

    private async void OpenFile(object? sender, RoutedEventArgs e)
    {
        if (_model is not { } model || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new() { Title = "Open a theme file", FileTypeFilter = [FileType] });
        if (files.Count == 0)
            return;
        try
        {
            using var reader = new StreamReader(await files[0].OpenReadAsync());
            if (ThemeFile.Read(await reader.ReadToEndAsync()) is { } theme)
                model.Edit(theme);
            else
                model.Message = "That file is not a Sudoku theme.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            model.Message = "That file could not be opened.";
        }
    }

    private async void SaveFile(object? sender, RoutedEventArgs e)
    {
        if (_model is not { } model || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var theme = model.Current;
        var file = await top.StorageProvider.SaveFilePickerAsync(new()
        {
            Title = "Save theme to a file",
            SuggestedFileName = string.Concat(theme.Name.Split(Path.GetInvalidFileNameChars())),
            DefaultExtension = ThemeFile.Extension[1..],
            FileTypeChoices = [FileType],
        });
        if (file is null)
            return;
        try
        {
            await using var writer = new StreamWriter(await file.OpenWriteAsync());
            await writer.WriteAsync(ThemeFile.Write(theme));
            model.Message = $"Saved {theme.Name} to {file.Name}.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            model.Message = "The theme could not be saved there.";
        }
    }
}
