using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Sudoku.Engine;
using Sudoku.Engine.Play;

namespace Sudoku.App;

/// <summary>Draws the grid and lets the mouse choose a cell. It works for any game type.</summary>
public sealed class BoardView : Control
{
    public static readonly StyledProperty<Game?> GameProperty = AvaloniaProperty.Register<BoardView, Game?>(nameof(Game));
    public static readonly StyledProperty<int> RevisionProperty = AvaloniaProperty.Register<BoardView, int>(nameof(Revision));
    public static readonly StyledProperty<bool> IsHiddenProperty = AvaloniaProperty.Register<BoardView, bool>(nameof(IsHidden));
    public static readonly StyledProperty<int> SelectedCellProperty =
        AvaloniaProperty.Register<BoardView, int>(nameof(SelectedCell), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> ShowMistakesProperty = AvaloniaProperty.Register<BoardView, bool>(nameof(ShowMistakes));
    public static readonly StyledProperty<HintView?> HintProperty = AvaloniaProperty.Register<BoardView, HintView?>(nameof(Hint));

    static BoardView() => AffectsRender<BoardView>(
        GameProperty, RevisionProperty, IsHiddenProperty, SelectedCellProperty, ShowMistakesProperty, HintProperty);

    public BoardView()
    {
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        ResourcesChanged += (_, _) => InvalidateVisual();
    }

    public Game? Game { get => GetValue(GameProperty); set => SetValue(GameProperty, value); }

    public int Revision { get => GetValue(RevisionProperty); set => SetValue(RevisionProperty, value); }

    /// <summary>Hides every digit while the game is paused.</summary>
    public bool IsHidden { get => GetValue(IsHiddenProperty); set => SetValue(IsHiddenProperty, value); }

    public int SelectedCell { get => GetValue(SelectedCellProperty); set => SetValue(SelectedCellProperty, value); }

    /// <summary>Marks digits that are not in the solution, not only repeated ones.</summary>
    public bool ShowMistakes { get => GetValue(ShowMistakesProperty); set => SetValue(ShowMistakesProperty, value); }

    /// <summary>The hint whose cells are outlined, if any.</summary>
    public HintView? Hint { get => GetValue(HintProperty); set => SetValue(HintProperty, value); }

    private GameType Type => Game?.Type ?? GameType.Classic;

    // Whole-pixel cells keep the grid lines sharp.
    private double CellSize => Math.Floor(Math.Min(Bounds.Width, Bounds.Height) / Type.Size);

    private Point Corner => new(
        Math.Floor((Bounds.Width - CellSize * Type.Size) / 2), Math.Floor((Bounds.Height - CellSize * Type.Size) / 2));

    /// <summary>Where a cell is drawn, relative to this control.</summary>
    public Rect CellBounds(int cell) => new(
        Corner.X + Type.ColumnOf(cell) * CellSize, Corner.Y + Type.RowOf(cell) * CellSize, CellSize, CellSize);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Game is null || IsHidden || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var at = e.GetPosition(this) - Corner;
        int row = (int)Math.Floor(at.Y / CellSize), column = (int)Math.Floor(at.X / CellSize);
        if (row < 0 || row >= Type.Size || column < 0 || column >= Type.Size)
            return;
        SelectedCell = row * Type.Size + column;
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        if (CellSize < 1)
            return;
        var board = new Rect(Corner, new Size(CellSize * Type.Size, CellSize * Type.Size));
        using (context.PushClip(new RoundedRect(board, 12)))
        {
            context.FillRectangle(Brush("SurfaceBrush"), board);
            if (Game is not null && !IsHidden)
                DrawCells(context, Game);
            DrawLines(context, board);
        }
        context.DrawRectangle(null, new Pen(Brush("StrongLineBrush"), 2), board, 12, 12);
    }

    private void DrawCells(DrawingContext context, Game game)
    {
        var chosen = game.Values[SelectedCell];
        for (var cell = 0; cell < Type.CellCount; cell++)
        {
            var bounds = CellBounds(cell);
            var digit = game.Values[cell];
            var fill = cell == SelectedCell ? "SelectedBrush"
                : chosen != 0 && digit == chosen ? "SameDigitBrush"
                : Type.Sees(cell, SelectedCell) ? "PeerBrush" : null;
            if (fill is not null)
                context.FillRectangle(Brush(fill), bounds);
            foreach (var house in Type.HousesOf(cell))
                if (Type.Houses[house] is { Kind: HouseKind.Diagonal, Number: var number })
                    context.DrawLine(new Pen(Brush("LineBrush"), Math.Max(2, CellSize * 0.05)),
                        number == 1 ? bounds.TopLeft : bounds.TopRight, number == 1 ? bounds.BottomRight : bounds.BottomLeft);
            if (cell == SelectedCell)
                context.DrawRectangle(new Pen(Brush("AccentBrush"), 2), bounds.Deflate(2));
            if (Hint?.Cells.Contains(cell) == true)
                context.DrawRectangle(null, new Pen(Brush("AccentBrush"), 3), bounds.Deflate(4), 6, 6);
            else if (Hint?.RuledOut.Contains(cell) == true)
                context.DrawRectangle(null, new Pen(Brush("AccentBrush"), 2, DashStyle.Dash), bounds.Deflate(4), 6, 6);

            if (digit == 0)
            {
                DrawNotes(context, game, cell, bounds);
                continue;
            }
            var wrong = game.IsConflict(cell) || (ShowMistakes && game.IsMistake(cell));
            var brush = Brush(wrong ? "ErrorBrush" : game.IsGiven(cell) ? "GivenBrush" : "EnteredBrush");
            DrawText(context, digit, bounds, CellSize * 0.56, brush, game.IsGiven(cell) ? FontWeight.SemiBold : FontWeight.Normal);
            if (wrong) // A mark as well as a colour, for players who cannot tell the colours apart.
                context.FillRectangle(brush, new Rect(bounds.X + CellSize * 0.3, bounds.Bottom - CellSize * 0.14, CellSize * 0.4, Math.Max(2, CellSize * 0.045)));
        }
    }

    private void DrawNotes(DrawingContext context, Game game, int cell, Rect bounds)
    {
        var inner = bounds.Deflate(CellSize * 0.06);
        double width = inner.Width / Type.BoxColumns, height = inner.Height / Type.BoxRows;
        for (var digit = 1; digit <= Type.Size; digit++)
            if (game.HasNote(cell, digit))
                DrawText(context, digit,
                    new Rect(inner.X + (digit - 1) % Type.BoxColumns * width, inner.Y + (digit - 1) / Type.BoxColumns * height, width, height),
                    Math.Min(height * 0.82, CellSize * 0.28), Brush("QuietBrush"), FontWeight.Medium);
    }

    private void DrawLines(DrawingContext context, Rect board)
    {
        var thin = new Pen(Brush("LineBrush"), 1);
        var thick = new Pen(Brush("StrongLineBrush"), Type.Regions is null ? 2 : 3);
        for (var i = 1; i < Type.Size; i++)
        {
            var at = i * CellSize + 0.5;
            context.DrawLine(thin, new(board.X + at, board.Y), new(board.X + at, board.Bottom));
            context.DrawLine(thin, new(board.X, board.Y + at), new(board.Right, board.Y + at));
        }

        // A thick edge wherever a box or region ends. Each reaches 1 px further, so corners join up.
        for (var cell = 0; cell < Type.CellCount; cell++)
        {
            var bounds = CellBounds(cell);
            if (Type.ColumnOf(cell) > 0 && BlockOf(cell) != BlockOf(cell - 1))
                context.DrawLine(thick, bounds.TopLeft + new Vector(0, -1), bounds.BottomLeft + new Vector(0, 1));
            if (Type.RowOf(cell) > 0 && BlockOf(cell) != BlockOf(cell - Type.Size))
                context.DrawLine(thick, bounds.TopLeft + new Vector(-1, 0), bounds.TopRight + new Vector(1, 0));
        }
    }

    private int BlockOf(int cell)
    {
        foreach (var house in Type.HousesOf(cell))
            if (Type.Houses[house].IsBlock)
                return house;
        return -1;
    }

    private void DrawText(DrawingContext context, int digit, Rect bounds, double size, IBrush brush, FontWeight weight)
    {
        var text = new FormattedText(digit.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(TextElementFont, FontStyle.Normal, weight), size, brush);
        context.DrawText(text, new(bounds.Center.X - text.Width / 2, bounds.Center.Y - text.Height / 2));
    }

    private FontFamily TextElementFont => GetValue(Avalonia.Controls.Documents.TextElement.FontFamilyProperty);

    private IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var found) && found is IBrush brush ? brush : Brushes.Magenta;
}
