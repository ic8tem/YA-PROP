#!/bin/bash
# avvia il programma e poi esegue comandi: "t:foto nome" | "t:clic x y" | "t:doppio x y" | "t:tasti testo" | "t:tasto Return" | "t:muovi x y" | "t:giu x y n" | "t:su x y n" (rotella)
D="$1"; X="$2"; OUT="$3"; shift 3
mkdir -p "$OUT"
pgrep -f "Xvfb :99" >/dev/null || (Xvfb :99 -screen 0 1366x768x24 >/dev/null 2>&1 & sleep 2)
export DISPLAY=:99
(cd "$D" && exec "./$X") > "$OUT/console.txt" 2>&1 &
PID=$!
T0=$(date +%s)
for s in "$@"; do
  t=${s%%:*}; c=${s#*:}; set -- $c
  while [ $(( $(date +%s) - T0 )) -lt "$t" ]; do sleep 0.2; done
  case "$1" in
    foto) import -window root "$OUT/$2.png";;
    muovi) xdotool mousemove "$2" "$3";;
    clic) xdotool mousemove "$2" "$3"; sleep 0.15; xdotool click 1;;
    doppio) xdotool mousemove "$2" "$3"; sleep 0.15; xdotool click --repeat 2 --delay 90 1;;
    tasti) xdotool type --delay 40 "$2";;
    tutto) xdotool key ctrl+a;;
    tasto) xdotool key "$2";;
    giu) for i in $(seq 1 "$4"); do xdotool mousemove "$2" "$3" click 5; done;;
    su) for i in $(seq 1 "$4"); do xdotool mousemove "$2" "$3" click 4; done;;
  esac
done
if kill -0 $PID 2>/dev/null; then echo "vivo"; kill $PID; else echo "CHIUSO"; fi
wait $PID 2>/dev/null
[ -f "$D/errore-avvio.txt" ] && { echo "--- errore-avvio"; cat "$D/errore-avvio.txt"; }
[ -f "$D/Dati/errori.txt" ] && { echo "--- errori"; cat "$D/Dati/errori.txt"; }
head -5 "$OUT/console.txt"
