#!/usr/bin/env bash
# Lance Unity en ligne de commande sur le projet, UNE instance à la fois
# (plusieurs agents/outils peuvent l'appeler en parallèle : ils attendent leur tour).
# Usage : tools/unity_batch.sh [--nographics] -executeMethod Classe.Methode [autres args Unity…]
# Le journal complet va dans $UNITY_LOG (défaut : /tmp/chmickair_unity_<pid>.log) ;
# les erreurs de compilation et les lignes [Ch'Mickair] sont affichées à la fin.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity}"
LOCK=/tmp/chmickair_unity.lock
LOG="${UNITY_LOG:-/tmp/chmickair_unity_$$.log}"
ARGS=()
NOGFX=""
for a in "$@"; do
  if [ "$a" = "--nographics" ]; then NOGFX="-nographics"; else ARGS+=("$a"); fi
done
waited=0
until mkdir "$LOCK" 2>/dev/null; do
  # Verrou orphelin (process mort) : on le libère.
  if [ -f "$LOCK/pid" ] && ! kill -0 "$(cat "$LOCK/pid")" 2>/dev/null; then rm -rf "$LOCK"; continue; fi
  [ $waited -eq 0 ] && echo "[unity_batch] Unity occupé, j'attends mon tour…"
  sleep 5; waited=$((waited+5))
done
echo $$ > "$LOCK/pid"
trap 'rm -rf "$LOCK"' EXIT
"$UNITY" -batchmode $NOGFX -quit -projectPath "$ROOT/unity/ChMickair" -logFile "$LOG" ${ARGS[@]+"${ARGS[@]}"}
code=$?
grep -E "error CS|\[Ch'Mickair\]|Exception:|Aborting batchmode" "$LOG" | sort -u | head -40
echo "[unity_batch] code de sortie $code — journal : $LOG"
exit $code
