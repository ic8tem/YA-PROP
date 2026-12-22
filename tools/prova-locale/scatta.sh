#!/bin/bash
# avvia il programma ($1 = cartella, $2 = eseguibile) sullo schermo virtuale e fa una foto a ogni tempo indicato: tempo:nome
D="$1"; X="$2"; OUT="$3"; shift 3
mkdir -p "$OUT"
pgrep -f "Xvfb :99" >/dev/null || (Xvfb :99 -screen 0 1366x768x24 >/dev/null 2>&1 & sleep 2)
export DISPLAY=:99
(cd "$D" && exec "./$X") > "$OUT/console.txt" 2>&1 &
PID=$!
T0=$(date +%s)
for s in "$@"; do
  t=${s%%:*}; n=${s#*:}
  while [ $(( $(date +%s) - T0 )) -lt "$t" ]; do sleep 0.3; done
  import -window root "$OUT/$n.png"
done
if kill -0 $PID 2>/dev/null; then echo "vivo"; kill $PID; else echo "CHIUSO"; fi
wait $PID 2>/dev/null
[ -f "$D/errore-avvio.txt" ] && { echo "--- errore-avvio"; cat "$D/errore-avvio.txt"; }
[ -f "$D/Dati/errori.txt" ] && { echo "--- errori"; cat "$D/Dati/errori.txt"; }
head -5 "$OUT/console.txt"
