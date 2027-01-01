namespace Sudoku.Engine;

public enum HouseKind { Row, Column, Box, Diagonal }

/// <summary>A group of cells that must hold every digit exactly once.</summary>
/// <param name="Kind">What the group looks like on the board.</param>
/// <param name="Number">Its position among groups of the same kind, counted from 1.</param>
/// <param name="Cells">The cell indexes it contains.</param>
public sealed record House(HouseKind Kind, int Number, IReadOnlyList<int> Cells)
{
    public override string ToString() => Kind switch
    {
        HouseKind.Row => $"row {Number}",
        HouseKind.Column => $"column {Number}",
        HouseKind.Box => $"box {Number}",
        _ => Number == 1 ? "the falling diagonal" : "the rising diagonal",
    };
}
