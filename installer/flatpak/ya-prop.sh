#!/bin/sh
# YA-PROP nel Flatpak: il programma sta in /app (sola lettura); YA-PROP.ini e Dati vanno in ~/.var/app/io.github.ic8tem.YA_PROP/data/YA-PROP
exec /app/lib/ya-prop/YA-PROP "$@"
