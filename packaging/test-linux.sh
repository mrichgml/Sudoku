#!/usr/bin/env bash
# Opens the AppImage on a virtual display with a fresh home folder, starts a game and checks that it is saved.
# Usage: packaging/test-linux.sh <AppImage> [screenshot.png]. Needs xvfb, xdotool and imagemagick.
set -euo pipefail
if [[ -z ${IN_XVFB:-} ]]; then
    IN_XVFB=1 exec xvfb-run -a -s '-screen 0 1280x900x24' "$0" "$@"
fi
chmod +x "$1"
export HOME=$(mktemp -d)
unset XDG_DATA_HOME DOTNET_ROOT
"$(realpath "$1")" & app=$!
trap 'kill $app 2>/dev/null || true' EXIT
window=$(timeout 60 xdotool search --sync --onlyvisible --name '^Sudoku$' | head -1)
echo "ok: the window opens"
sleep 3
xdotool windowfocus "$window" key Tab key space # The first level, Beginner.
for _ in {1..40}; do [[ -f $HOME/.local/share/Sudoku/game.json ]] && break; sleep .5; done
[[ -n ${2:-} ]] && { sleep 1; import -window root "$2"; }
[[ -f $HOME/.local/share/Sudoku/game.json ]] || { echo "FAILED: no game was saved"; exit 1; }
echo "ok: a game starts and is saved"
