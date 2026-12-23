**YA-PROP**: la propagazione HF dalla tua stazione, su mappa, fino ai 50 MHz. A cura di Costantino Cerrotta IC8TEM.
*HF propagation from your station, on a map, up to 50 MHz. By Costantino Cerrotta IC8TEM.*

## 1.2.0

**Corretto**
- **L'orizzonte vale per ogni antenna**: con il terreno reale acceso, la mappa non dà più aperte le direzioni chiuse da un monte quando l'antenna è isotropa, un file di VOACAP o un'antenna di YA-NEC senza il lobo di quella banda. Il fascione avvisa quando il lobo manca.
- **Isole IOTA al posto giusto**: i gruppi a ovest di Greenwich finivano dall'altra parte del mondo.
- **Le 71 antenne di VOACAP** tornano nel programma: nella 1.0.0 e nella 1.1.0 non si caricavano.

**Nuovo**
- **Impostazioni a linguette**: Stazione, Previsione, Mappa, Spot e cluster, Decodifiche e log, UDP, Programma. Nel fascione resta solo quello che si cambia guardando la mappa.
- **Antenne di YA-NEC con il loro nome** nel menu «Antenna». Si può dare un nome anche ai file già importati. È pronta l'importazione del file «Esporta per YA-PROP», con il diagramma in tutte le direzioni e le due polarizzazioni: il pulsante arriverà con la prossima versione di YA-NEC.
- **IOTA in risalto**: con il file dxcc_matches_one_iota.json si evidenziano i gruppi che valgono per un intero paese DXCC. Ingrandendo si vedono i nomi e i riquadri.

Guida: [docs/PROPAGAZIONE.md](https://github.com/ic8tem/YA-PROP/blob/main/docs/PROPAGAZIONE.md). I dati delle ionosonde GIRO (Lowell GIRO Data Center) hanno licenza CC BY-NC-SA 4.0: solo uso non commerciale. Note precedenti: [1.1.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.1.0), [1.0.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.0.0).

---

*Fixed: with real terrain on, the horizon now applies to every antenna, so the map no longer shows directions blocked by a mountain as open; IOTA groups west of Greenwich are in the right place; the 71 VOACAP antennas load again. New: settings window with tabs and a shorter side panel; YA-NEC antennas listed by name, with import of the new "Export for YA-PROP" file (all directions, both polarisations; the button comes with the next YA-NEC version); IOTA groups covering a whole DXCC entity are highlighted. GIRO data: CC BY-NC-SA 4.0, non-commercial use only.*

## Quale file / Which file

| Sistema / System | File |
|---|---|
| Windows 10/11 | `windows-x64-setup.exe` (o/or `-portatile.zip`) |
| Windows 7 SP1/8.1 | `windows7-x64-setup.exe`, `windows7-x86-setup.exe` (.NET Framework 4.8) |
| Linux | `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `.flatpak` |
| Mac (14+) | `mac-apple-silicon.dmg`, `mac-intel.dmg` |

I programmi non sono firmati da Microsoft né da Apple: al primo avvio Windows o macOS possono chiedere conferma.
*The programs are not signed by Microsoft or Apple: Windows or macOS may ask for confirmation on first launch.*
