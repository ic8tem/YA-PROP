#!/usr/bin/env bash
# YA-PROP - pacchetto Arch Linux / Manjaro / EndeavourOS / Arch Linux ARM (.pkg.tar.zst), dai file gia' compilati per Linux.
# Si costruisce con makepkg in un contenitore Docker archlinux (l'architettura del contenitore non conta), come in YA-NEC.
# Installa in /opt/YA-PROP; impostazioni e dati stanno in /opt/YA-PROP/data, scrivibile da tutti (accanto al programma, niente cartelle
# nascoste nella home). Il file installato-da-pacchetto spegne l'aggiornamento automatico: YA-PROP avvisa soltanto, si aggiorna con pacman.
# Si installa con: sudo pacman -U ya-prop-<versione>-1-<arch>.pkg.tar.zst
# Uso: make-arch.sh <arch: x86_64|aarch64> <versione> <cartella YA-PROP compilata> <cartella di uscita>
set -euo pipefail
ARCH="$1"; VERSION="$2"; SRC="$3"; OUT="$4"
RADICE="$(cd "$(dirname "$0")/../.." && pwd)"
W="$(mktemp -d)"; R="$W/albero"
mkdir -p "$R/opt" "$R/usr/bin" "$R/usr/share/applications" "$R/usr/share/icons/hicolor/256x256/apps" "$R/usr/share/icons/hicolor/512x512/apps"
cp -a "$SRC" "$R/opt/YA-PROP"
touch "$R/opt/YA-PROP/installato-da-pacchetto"
chmod 755 "$R/opt/YA-PROP/YA-PROP"
ln -s /opt/YA-PROP/YA-PROP "$R/usr/bin/ya-prop"
sed 's/^Icon=.*/Icon=ya-prop/' "$RADICE/installer/flatpak/io.github.ic8tem.YA_PROP.desktop" > "$R/usr/share/applications/ya-prop.desktop"
cp "$RADICE/assets/ya-prop-256.png" "$R/usr/share/icons/hicolor/256x256/apps/ya-prop.png"
cp "$RADICE/assets/ya-prop-512.png" "$R/usr/share/icons/hicolor/512x512/apps/ya-prop.png"
PV="${VERSION//-/_}"
cat > "$W/ya-prop.install" <<'EOI'
post_install() {
  mkdir -p /opt/YA-PROP/data && chmod -R a+rwX /opt/YA-PROP/data
  command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q /usr/share/applications || true
}
post_upgrade() { post_install; }
EOI
cat > "$W/PKGBUILD" <<EOP
pkgname=ya-prop
pkgver=${PV}
pkgrel=1
pkgdesc="YA-PROP - HF propagation maps from your station: VOACAP forecast, MUF, sporadic E, ionosondes"
arch=('${ARCH}')
url="https://github.com/ic8tem/YA-PROP"
license=('GPL-3.0-or-later')
depends=('fontconfig' 'icu' 'libx11' 'libice' 'libsm' 'openssl')
install=ya-prop.install
options=('!strip' '!debug')
package() {
  cp -a "\$startdir/albero/." "\$pkgdir/"
}
EOP
docker run --rm --platform linux/amd64 -v "$W:/w" archlinux:base-devel bash -c "
  set -e
  sed -i 's/^CARCH=.*/CARCH=\"${ARCH}\"/' /etc/makepkg.conf
  useradd -m b && chown -R b /w
  su b -c 'cd /w && makepkg --nodeps --skipinteg -f'
  chmod -R a+rwX /w
"
mkdir -p "$OUT"
cp "$W"/ya-prop-*.pkg.tar.zst "$OUT/"
(cd "$OUT" && for f in ya-prop-*.pkg.tar.zst; do sha256sum "$f" > "$f.sha256"; done; ls -la ya-prop-*)
