#!/usr/bin/env bash
# YA-PROP - pacchetto Arch Linux / Manjaro / EndeavourOS / Arch Linux ARM (.pkg.tar.zst), ricavato dal .deb della stessa
# architettura (stessi file, vedi make-deb.sh). Si costruisce con makepkg in un contenitore Docker archlinux (l'architettura del
# contenitore non conta), come in YA-NEC. Si installa con: sudo pacman -U ya-prop-<versione>-1-<arch>.pkg.tar.zst
# Uso: make-arch.sh <arch: x86_64|aarch64> <versione> <file .deb> <cartella di uscita>
set -euo pipefail
ARCH="$1"; VERSION="$2"; DEB="$3"; OUT="$4"
W="$(mktemp -d)"
mkdir -p "$W/albero"
dpkg-deb -x "$DEB" "$W/albero"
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
