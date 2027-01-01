# Sudoku

A desktop Sudoku game for Windows, Linux and, later, Mac. You can play Classic at five levels. Mini and Diagonal boards and hints come next.

## Play

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet run -c Release --project src/Sudoku.App
```

| Key | Action |
| --- | --- |
| Arrows | Move around the board |
| 1 to 9 | Enter a digit, or clear it if it is already there |
| N | Switch notes on or off |
| Delete, Backspace or 0 | Erase |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| P | Pause |

The game saves after every move, in `%LOCALAPPDATA%\Sudoku` on Windows and `~/.local/share/Sudoku` on Linux.

## Themes

Choose **Themes** to pick one of six built-in themes, or copy one and change its five colours. The app works out the other shades, and warns you when digits or the selected cell would be hard to see. You can save a theme to a `.sudokutheme` file and open it on another computer.

To change how shades are worked out, edit `src/Sudoku.App/Themes/Palette.cs`.

## What is here

- `src/Sudoku.App`: the game window, built with Avalonia.
- `src/Sudoku.Engine`: game types, solvers, level rating, hints, the puzzle generator, and the state of a game in play. It has no interface code.
- `tools/Sudoku.Tool`: a command-line tool that makes, rates and measures puzzles.
- `tests`: automated tests for the engine and the window. Set `SUDOKU_SCREENSHOTS` to a folder to save pictures of the window.

## Test and explore

```
dotnet test
dotnet run -c Release --project tools/Sudoku.Tool -- generate --type classic --level hard --count 3
dotnet run -c Release --project tools/Sudoku.Tool -- rate --puzzle 53..7....6..195....98....6.8...6...34..8.3..17...2...6.6....28....419..5....8..79
dotnet run -c Release --project tools/Sudoku.Tool -- measure --count 100
```

`rate` prints every step of the solution with its reason.

## Levels

A level is set by the hardest technique a puzzle needs, not by how many digits it starts with.

| Level | Hardest technique |
| --- | --- |
| Beginner | Last empty cell; hidden singles in a box |
| Easy | Hidden singles in a row, column or diagonal |
| Medium | Naked singles, pointing pairs, box-line reduction |
| Hard | Naked and hidden pairs and triples |
| Expert | X-Wing, XY-Wing, simple colouring, Swordfish |

Classic and Diagonal have every level. Small grids rarely need the harder techniques, so Mini 4×4 has Beginner only, and Mini 6×6 has every level except Hard.

To retune levels, edit `src/Sudoku.Engine/Solving/Technique.cs`.
