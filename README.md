# Sudoku

A desktop Sudoku game for Windows, Linux and, later, Mac. The puzzle engine is done; the app itself comes next.

## What is here

- `src/Sudoku.Engine`: game types, solvers, level rating, hints and the puzzle generator. It has no interface code.
- `tools/Sudoku.Tool`: a command-line tool that makes, rates and measures puzzles.
- `tests/Sudoku.Engine.Tests`: automated tests.

## Try it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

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
