#!/usr/bin/env bash
# Comme tools/unity_batch.sh (même verrou), mais sans -quit : l'essai en lecture sort par EditorApplication.Exit.
set -u
ROOT=/Users/chmick/Documents/Chmickair
UNITY=/Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity
LOCK=/tmp/chmickair_unity.lock
LOG="$1"; shift
until mkdir "$LOCK" 2>/dev/null; do
  if [ -f "$LOCK/pid" ] && ! kill -0 "$(cat "$LOCK/pid")" 2>/dev/null; then rm -rf "$LOCK"; continue; fi
  sleep 5
done
echo $$ > "$LOCK/pid"
trap 'rm -rf "$LOCK"' EXIT
"$UNITY" -batchmode -projectPath "$ROOT/unity/ChMickair" -logFile "$LOG" "$@"
code=$?
grep -E "error CS|\[Ch'Mickair\]|Exception:" "$LOG" | sort -u | head -80
echo "code $code"
