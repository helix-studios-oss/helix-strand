#!/usr/bin/env bash
# Runs the debug build of Strand Editor on Linux under Xvfb and drives it with keys:
# it opens the scene given on the command line, F5 starts the MonoGame player on it, F5 stops it,
# an edit marks the window title, and closing with unsaved changes asks first.
#
# Needs: a debug build (cargo build), strand-play built in the repository
# (dotnet build engines/monogame/Strand.MonoGame.Player), Xvfb, xdotool, ImageMagick's import,
# and python3 with python-xlib. Screenshots go to $OUT (default /tmp/strand-editor-smoke).
# BIN runs another build, such as target/release/strand-editor with the bundled players.
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
repo="$(cd "$here/../.." && pwd)"
out="${OUT:-/tmp/strand-editor-smoke}"
mkdir -p "$out"
work="$(mktemp -d)"
cp -r "$repo/engines/stage/demo/." "$work/"
scene="$work/basics.scene.json"

export WEBKIT_DISABLE_DMABUF_RENDERER=1 LIBGL_ALWAYS_SOFTWARE=1
display=":$((RANDOM % 500 + 100))"
Xvfb "$display" -screen 0 1600x1000x24 >/dev/null 2>&1 &
xvfb=$!
export DISPLAY="$display"
editor=""
cleanup() {
  [ -n "$editor" ] && kill "$editor" 2>/dev/null || true
  pkill -f "strand-play $scene" 2>/dev/null || true
  kill "$xvfb" 2>/dev/null || true
}
trap cleanup EXIT
sleep 1

# Polls a command for up to $1 seconds.
wait_for() {
  local seconds=$1 what=$2
  shift 2
  for _ in $(seq $((seconds * 4))); do
    if "$@" >/dev/null 2>&1; then return 0; fi
    sleep 0.25
  done
  echo "smoke: timed out waiting for $what" >&2
  import -window root "$out/failure.png" || true
  exit 1
}
title_is() { [ "$(xdotool getwindowname "$win")" = "$1" ]; }
playing() { pgrep -f "strand-play $scene"; }
stopped() { ! pgrep -f "strand-play $scene"; }

"${BIN:-$here/target/debug/strand-editor}" "$scene" >"$out/editor.log" 2>&1 &
editor=$!
wait_for 60 "the editor window" xdotool search --name "Strand Editor"
win="$(xdotool search --name "Strand Editor" | head -1)"
wait_for 30 "the startup scene in the title" title_is "basics.scene.json · Strand Editor"
sleep 1
import -window root "$out/1-open.png"
echo "smoke: the scene from the command line is open"

xdotool windowfocus --sync "$win"
xdotool key --window "$win" F5
wait_for 30 "strand-play to start" playing
sleep 3
import -window root "$out/2-playing.png"
echo "smoke: F5 started strand-play on the scene"

xdotool windowfocus --sync "$win"
xdotool key --window "$win" F5
wait_for 10 "strand-play to stop" stopped
echo "smoke: F5 stopped it"

# Select the Door in the hierarchy and nudge it.
xdotool mousemove --window "$win" 150 235 click 1
sleep 0.5
xdotool key --window "$win" Right
wait_for 10 "the unsaved-changes mark in the title" title_is "• basics.scene.json · Strand Editor"
echo "smoke: an edit marks the title"

python3 - "$win" <<'EOF'
import sys
from Xlib import X, display, protocol
d = display.Display()
w = d.create_resource_object("window", int(sys.argv[1]))
ev = protocol.event.ClientMessage(window=w, client_type=d.intern_atom("WM_PROTOCOLS"), data=(32, [d.intern_atom("WM_DELETE_WINDOW"), X.CurrentTime, 0, 0, 0]))
w.send_event(ev, event_mask=X.NoEventMask)
d.flush()
EOF
wait_for 10 "the unsaved-changes dialog" xdotool search --name "^Unsaved changes$"
kill -0 "$editor"
import -window root "$out/3-close.png"
echo "smoke: closing with unsaved changes asks first"
echo "smoke: all checks passed (screenshots in $out)"
