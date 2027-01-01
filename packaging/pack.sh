#!/usr/bin/env bash
# Builds the Windows installer and the Linux AppImage into artifacts/installers. Runs on Linux.
# Usage: packaging/pack.sh <version>, for example 1.1.0
set -euo pipefail
cd "$(dirname "$0")/.."
version=${1:?Give a version, for example 1.1.0}
out=artifacts/installers
rm -rf artifacts/publish artifacts/releases "$out"
mkdir -p "$out"
dotnet tool restore

pack() { # <rid> <vpk system> <main file> <icon> [more vpk options]
    local rid=$1 system=$2 main=$3 icon=$4
    shift 4
    dotnet publish src/Sudoku.App -c Release -r "$rid" --self-contained -p:Version="$version" -o "artifacts/publish/$rid"
    # The ID names the install folder under %LOCALAPPDATA%. It must not be "Sudoku": saved games
    # live in that folder, and uninstalling would delete them.
    dotnet vpk "[$system]" pack --packId mrichgml.Sudoku --packTitle Sudoku --packAuthors mrichgml \
        --packVersion "$version" --packDir "artifacts/publish/$rid" --runtime "$rid" \
        --mainExe "$main" --icon "$icon" --outputDir "artifacts/releases/$rid" "$@"
}

pack win-x64 win Sudoku.exe packaging/icon.ico
pack linux-x64 linux Sudoku packaging/icon.png --categories 'Game;LogicGame;'

cp artifacts/releases/win-x64/*Setup.exe "$out/Sudoku-$version-Windows-Setup.exe"
cp artifacts/releases/linux-x64/*.AppImage "$out/Sudoku-$version-Linux.AppImage"
ls -l "$out"
