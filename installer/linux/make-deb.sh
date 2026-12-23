#!/usr/bin/env bash
# YA-PROP - pacchetto .deb (Debian, Ubuntu, Mint, Raspberry Pi OS a 64 bit) dai file gia' compilati per Linux.
# Installa in /opt/YA-PROP; impostazioni e dati stanno in /opt/YA-PROP/data, scrivibile da tutti (accanto al programma, niente cartelle
# nascoste nella home), come in YA-NEC. Il file installato-da-pacchetto spegne l'aggiornamento automatico: YA-PROP avvisa soltanto.
# Si installa con: sudo apt install ./ya-prop_<versione>_<arch>.deb
# Uso: make-deb.sh <arch: amd64|arm64> <versione> <cartella YA-PROP compilata> <cartella di uscita>
set -euo pipefail
ARCH="$1"; VERSION="$2"; SRC="$3"; OUT="$4"
RADICE="$(cd "$(dirname "$0")/../.." && pwd)"
R="$(mktemp -d)"; chmod 755 "$R"
mkdir -p "$R/DEBIAN" "$R/opt" "$R/usr/bin" "$R/usr/share/applications" "$R/usr/share/icons/hicolor/256x256/apps" "$R/usr/share/icons/hicolor/512x512/apps"
cp -r "$SRC" "$R/opt/YA-PROP"
touch "$R/opt/YA-PROP/installato-da-pacchetto"
chmod -R u=rwX,go=rX "$R/opt/YA-PROP"; chmod 755 "$R/opt/YA-PROP/YA-PROP"
ln -s /opt/YA-PROP/YA-PROP "$R/usr/bin/ya-prop"
sed 's/^Icon=.*/Icon=ya-prop/' "$RADICE/installer/flatpak/io.github.ic8tem.YA_PROP.desktop" > "$R/usr/share/applications/ya-prop.desktop"
cp "$RADICE/assets/ya-prop-256.png" "$R/usr/share/icons/hicolor/256x256/apps/ya-prop.png"
cp "$RADICE/assets/ya-prop-512.png" "$R/usr/share/icons/hicolor/512x512/apps/ya-prop.png"
cat > "$R/DEBIAN/control" <<EOC
Package: ya-prop
Version: $VERSION
Section: hamradio
Priority: optional
Architecture: $ARCH
Installed-Size: $(du -sk "$R" | cut -f1)
Depends: libc6, libfontconfig1, libice6, libsm6, libx11-6
Recommends: libssl3 | libssl3t64 | libssl1.1, ca-certificates
Maintainer: IC8TEM <ic8tem@users.noreply.github.com>
Homepage: https://github.com/ic8tem/YA-PROP
Description: YA-PROP - HF propagation maps (VOACAP forecast, MUF, sporadic E)
 Mappe della propagazione HF dalla tua stazione: previsione VOACAP, MUF, E sporadico, ionosonde.
 Self-contained: .NET is included.
EOC
cat > "$R/DEBIAN/postinst" <<'EOP'
#!/bin/sh
mkdir -p /opt/YA-PROP/data && chmod -R a+rwX /opt/YA-PROP/data
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q /usr/share/applications || true
exit 0
EOP
chmod 755 "$R/DEBIAN/postinst"
mkdir -p "$OUT"
dpkg-deb --root-owner-group -Zxz --build "$R" "$OUT/ya-prop_${VERSION}_${ARCH}.deb"
(cd "$OUT" && sha256sum "ya-prop_${VERSION}_${ARCH}.deb" > "ya-prop_${VERSION}_${ARCH}.deb.sha256")
