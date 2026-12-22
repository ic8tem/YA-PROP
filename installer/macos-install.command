#!/bin/sh
# YA-PROP - installazione per Mac nella cartella personale ~/YA-PROP (YA-PROP.app, YA-PROP.ini e cartella Dati insieme)
SRC="$(cd "$(dirname "$0")" && pwd)"
DEST="$HOME/YA-PROP"
echo "Installo YA-PROP in $DEST"
mkdir -p "$DEST"
rm -rf "$DEST/YA-PROP.app"
cp -R "$SRC/YA-PROP.app" "$DEST/"
# il programma non e' firmato da Apple: tolgo il blocco di "scaricato da Internet"
xattr -dr com.apple.quarantine "$DEST/YA-PROP.app" 2>/dev/null || true
echo "Fatto. Apro YA-PROP..."
open "$DEST/YA-PROP.app"
