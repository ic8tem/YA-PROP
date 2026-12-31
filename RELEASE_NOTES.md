**YA-PROP**: la propagazione HF dalla tua stazione, su mappa, fino ai 50 MHz. A cura di Costantino Cerrotta IC8TEM.
*HF propagation from your station, on a map, up to 50 MHz. By Costantino Cerrotta IC8TEM.*

## 1.3.2

Suggerimenti di Paolo IK6BFH. *Suggested by Paolo IK6BFH.*

**Nuovo**
- **Clic su una stazione della mappa: la radio va sulla sua frequenza** e la mappa mostra la sua banda. È spento di serie: si accende in Impostazioni › Radio, con Log4OM 2, OmniRig o rigctld. Mentre la radio trasmette la frequenza non cambia, e nemmeno se la radio non sa dire se sta trasmettendo. Il modo di emissione non si tocca. *Click a station on the map: the radio goes to its frequency and the map shows its band. Off by default: turn it on in Settings › Radio, with Log4OM 2, OmniRig or rigctld. The frequency never changes while the radio is transmitting, nor if the radio cannot say whether it is. The mode is left alone.*

**Corretto**
- Le decodifiche nuove compaiono sulla mappa in un paio di secondi, non più al prossimo aggiornamento: con «Auto» nella tendina Banda, dopo un cambio di banda la mappa non resta più vuota. *New decodes appear on the map within a couple of seconds instead of at the next refresh: with "Auto" in the Band list, the map no longer stays empty after a band change.*

Provato con rigctld e una radio simulata, non ancora con una radio vera, OmniRig o Log4OM: segnalazioni benvenute. *Tested with rigctld and a simulated radio, not yet with a real radio, OmniRig or Log4OM: reports are welcome.*

## 1.3.1

**Nuovo**
- **Log4OM 2**: con «Auto» nella tendina Banda, banda e modo si leggono direttamente da Log4OM, con qualunque sistema comandi la radio. Si sceglie in Impostazioni › Radio; nelle impostazioni di Log4OM il controllo remoto (UDP) deve essere acceso. YA-PROP legge soltanto. *Log4OM 2: with "Auto" in the Band list, band and mode are read directly from Log4OM, however it controls the radio. Choose it in Settings › Radio; remote control (UDP) must be on in Log4OM's settings. Read-only.*
- «Trova i log sul computer» trova il database SQLite che Log4OM sta usando, in qualunque cartella sia. *"Find the logs on this computer" now finds the SQLite database Log4OM is using, wherever it is.*

Provato con un Log4OM simulato, non ancora con uno vero: segnalazioni benvenute. *Tested against a simulated Log4OM, not a real one yet: reports are welcome.*

## 1.3.0

Dai suggerimenti di Paolo IK6BFH. *From the suggestions of Paolo IK6BFH.*

**Nuovo**
- **Banda e modo dalla radio**: con la voce «Auto» della tendina Banda il programma segue NBMODES, WSJT-X, JTDX o MSHV (UDP), OmniRig (Windows) o rigctld di Hamlib. Legge soltanto, non comanda mai la radio. A scelta, la stazione scelta nel programma digitale diventa la destinazione. Si imposta in Impostazioni › Radio. *Band and mode from the radio: with "Auto" in the Band list the program follows NBMODES, WSJT-X, JTDX or MSHV (UDP), OmniRig (Windows) or Hamlib's rigctld. Read-only. Optionally the station selected in the digital program becomes the destination. See Settings › Radio.*
- **Attività CW**: linguetta come quella dell'FT8, con gli spot della Reverse Beacon Network. *CW activity tab, like the FT8 one, with Reverse Beacon Network spots.*
- **Chi mi sente**: elenco delle stazioni che ti hanno ricevuto nell'ultima ora, con frequenza, SNR ricevuto e previsto, distanza, azimut e fonte. A scelta anche sulla mappa (di serie spento). *"Who hears me": list of the stations that received you in the last hour, with frequency, received and predicted SNR, distance, azimuth and source; optionally on the map (off by default).*
- **SP e LP a confronto**: ogni casella mostra la via più favorevole, con un segno dove conviene la via lunga. *Short and long path compared: each cell shows the better one, with a mark where the long path wins.*
- **Antenna fissa o rotativa per ogni banda**, in «Per banda…». *Fixed or rotatable antenna for each band.*
- **Ora UTC e ora locale** insieme. *UTC and local time together.*
- **Un solo mondo**: mappa centrata sulla stazione, senza continenti ripetuti. *Single world: map centred on your station, no repeated continents.*
- I suggerimenti dei puntini blu e rossi elencano gli **spot usati per la correzione**: nominativo, SNR, fonte. *The tooltips of the blue and red dots list the spots used for the correction: callsign, SNR, source.*

Il collegamento a OmniRig e quello alla RBN dal vivo non sono stati provati con una radio vera prima della pubblicazione: segnalazioni benvenute. *OmniRig and live RBN spots were not tested with a real radio before release: reports are welcome.*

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
