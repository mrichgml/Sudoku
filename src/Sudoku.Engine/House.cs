namespace Sudoku.Engine;

public enum HouseKind { Row, Column, Box, Region, Diagonal }

/// <summary>A group of cells that must hold every digit exactly once.</summary>
/// <param name="Kind">What the group looks like on the board.</param>
/// <param name="Number">Its position among groups of the same kind, counted from 1.</param>
/// <param name="Cells">The cell indexes it contains.</param>
public sealed record House(HouseKind Kind, int Number, IReadOnlyList<int> Cells)
{
    /// <summary>Whether this is a block of neighbouring cells, square or irregular.</summary>
    public bool IsBlock => Kind is HouseKind.Box or HouseKind.Region;

    public override string ToString() => Kind switch
    {
        HouseKind.Row => $"row {Number}",
        HouseKind.Column => $"column {Number}",
        HouseKind.Box => $"box {Number}",
        // Players cannot see region numbers, so name it by its first cell.
        HouseKind.Region => $"the region starting at r{Cells[0] / Cells.Count + 1}c{Cells[0] % Cells.Count + 1}",
        _ => Number == 1 ? "the falling diagonal" : "the rising diagonal",
    };
}
