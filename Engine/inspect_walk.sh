#!/bin/zsh
# Render the actual Metal player offscreen. Unity's CPU-only mode cannot
# verify the lens and cuticle shaders. Do not start while FlyLab is open.
set -eu
cd "${0:A:h:h}"
if pgrep -x -U "$(id -u)" FlyLab >/dev/null; then
    echo "FlyLab sigue abierto. No se iniciará otra sesión." >&2
    exit 73
fi
player="${FLY_TARGET:-Build/FlyLab.app}/Contents/MacOS/FlyLab"
log="${FLY_LOG:-/tmp/fly-walk.log}"
"$player" -batchmode -screen-fullscreen 0 -screen-width "${WIDTH:-1440}" -screen-height "${HEIGHT:-900}" -verifyFly -walkFly "$@" -logFile "$log" > /tmp/fly-walk-stdout.log 2>&1 || {
    tail -45 "$log";exit 1
}
grep -E 'Walking and recovery verified|Walk clip saved' "$log"
