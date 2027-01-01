# Sudoku

A desktop Sudoku game for Windows, Linux and, later, Mac. You can play Classic, Mini (4×4 and 6×6), Diagonal, Jigsaw and Killer puzzles at up to five levels, or the daily puzzle that is the same for everyone.

## Install

Download from the [releases page](https://github.com/mrichgml/Sudoku/releases). You do not need to install .NET.

- **Windows 10 or 11:** run `Sudoku-…-Windows-Setup.exe`. It installs for your account only, without administrator rights, and adds Start menu and desktop shortcuts. The installer is not signed yet, so Windows may warn about it: choose **More info**, then **Run anyway**.
- **Linux (64-bit Intel or AMD):** make `Sudoku-…-Linux.AppImage` executable and open it. There is nothing to install.

To change version on Windows, run the other installer. It replaces whatever version you have, older or newer, after asking once, and closes the game if it is open. On Linux, replace the old file with the new one.

Changing version and uninstalling both keep your saved game, themes and statistics.

## Play

To run from source, you need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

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
| H | Hint, then the next step of the hint |
| P | Pause |

The game saves after every move, in `%LOCALAPPDATA%\Sudoku` on Windows and `~/.local/share/Sudoku` on Linux.

## Help, hints and statistics

**Help** switches three things on or off for each level: showing mistakes, filling in notes at the start, and hints. A hint explains each step that leads to the next digit. **Statistics** shows how many games you have finished, your best and average times, and your daily puzzle streak. Best times leave out games where you used a hint.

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

When every one of a digit is on the board, its key is filled in and ticked. A digit that visibly breaks a rule does not count.

Only one game is open at a time. A new game replaces the one before it. Starting Sudoku again closes the window that was open and carries on from there.

## Enter your own puzzle

Choose **New game**, pick Classic, Mini or Diagonal, then **Enter your own puzzle**. Type the digits row by row, with 0 for an empty cell, or paste them as text. Sudoku checks that there is exactly one solution before you start. These games do not count in the statistics.

## Make the installers

Publishing a GitHub release with a tag such as `v1.1.0` builds the installers, tests them on Windows and Linux, and attaches them to the release. Every pull request builds test copies too.

To build them yourself on Linux, install `squashfs-tools` and run `packaging/pack.sh 1.1.0`. They appear in `artifacts/installers`.

## Levels

A level is set by the hardest technique a puzzle needs, not by how many digits it starts with.

| Level | Hardest technique |
| --- | --- |
| Beginner | Last empty cell; hidden singles in a box or region |
| Easy | Hidden singles in a row, column or diagonal |
| Medium | Naked singles, pointing pairs, box-line reduction |
| Hard | Naked and hidden pairs and triples |
| Expert | X-Wing, XY-Wing, simple colouring, Swordfish |

Killer puzzles start empty: the digits in each dashed cage are all different and add up to its total. They also use these techniques:

| Level | Killer technique |
| --- | --- |
| Beginner | Last cell of a cage; totals with only one possible set of digits |
| Easy | Digits that no set can use; the rule of 45 for one row, column or box |
| Medium | Digits a cage must contain; totals checked against each cell's possible digits |
| Hard | The rule of 45 across two to four rows, columns or boxes |

Classic, Diagonal, Jigsaw and Killer have every level. Every Jigsaw puzzle has its own region shapes. Small grids rarely need the harder techniques, so Mini 4×4 has Beginner only, and Mini 6×6 has every level except Hard.

To retune levels, edit `src/Sudoku.Engine/Solving/Technique.cs`.
