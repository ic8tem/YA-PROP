**YA-PROP**: la propagazione HF dalla tua stazione, su mappa, fino ai 50 MHz. A cura di Costantino Cerrotta IC8TEM.
*HF propagation from your station, on a map, up to 50 MHz. By Costantino Cerrotta IC8TEM.*

## 1.2.6

**Nuovo**
- Pulsanti **GitHub** (la pagina del programma) e **Ko-fi** nella finestra principale. *New: GitHub and Ko-fi buttons in the main window.*

## 1.2.5

**Corretto**
- Passando col mouse sui pulsanti della barra («Aggiorna ora», «Vista intera», «Impostazioni»…) e sulle tendine, il testo diventava illeggibile: il tema metteva il suo grigio chiaro con il testo nero. Ora ogni pulsante tiene i suoi colori, un po' più chiari al passaggio e più scuri alla pressione, anche col tema notte. Segnalato da IU5HIU Simona.

Il resto del programma è lo stesso della 1.2.4. Guida: [docs/PROPAGAZIONE.md](https://github.com/ic8tem/YA-PROP/blob/main/docs/PROPAGAZIONE.md). I dati delle ionosonde GIRO (Lowell GIRO Data Center) hanno licenza CC BY-NC-SA 4.0: solo uso non commerciale. Note precedenti: [1.2.4](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.4), [1.2.3](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.3), [1.2.2](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.2), [1.2.1](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.1), [1.2.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.0), [1.1.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.1.0), [1.0.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.0.0).

---

*Fixed: hovering over toolbar buttons and drop-downs made their text unreadable; buttons now keep their own colours (also in the night theme). Reported by IU5HIU Simona. The rest is the same as 1.2.4. GIRO data: CC BY-NC-SA 4.0, non-commercial use only.*

## Quale file / Which file

| Sistema / System | File |
|---|---|
| Windows 10/11 | `windows-x64-setup.exe` (o/or `-portatile.zip`) |
| Windows 7 SP1/8.1 | `windows7-x64-setup.exe`, `windows7-x86-setup.exe` (.NET Framework 4.8) |
| Linux | `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `.flatpak` |
| Debian, Ubuntu, Mint, Raspberry Pi OS 64 bit | `amd64.deb`, `arm64.deb` (`sudo apt install ./…`) |
| Arch, Manjaro, EndeavourOS | `x86_64.pkg.tar.zst`, `aarch64.pkg.tar.zst` (`sudo pacman -U …`) |
| Windows 10/11 32 bit, Windows 11 ARM | `windows-x86-setup.exe`, `windows-arm64-setup.exe` (o/or `-portatile.zip`) |
| Fedora, openSUSE | `x86_64.rpm`, `aarch64.rpm`, `armv7hl.rpm` |
| Slackware | `x86_64-1_ic8tem.txz`, `aarch64-1_ic8tem.txz` |
| Alpine | `alpine-x64.tar.gz`, `alpine-arm64.tar.gz` |
| Raspberry Pi OS 32 bit | `armhf.deb`, `linux-armv7l.tar.gz` |
| Altri Linux / Any other Linux | `x86_64.AppImage`, `aarch64.AppImage` |
| Mac (14+) | `mac-apple-silicon.dmg`, `mac-intel.dmg` |

I programmi non sono firmati da Microsoft né da Apple: al primo avvio Windows o macOS possono chiedere conferma.
*The programs are not signed by Microsoft or Apple: Windows or macOS may ask for confirmation on first launch.*
