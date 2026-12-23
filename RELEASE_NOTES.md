**YA-PROP**: la propagazione HF dalla tua stazione, su mappa, fino ai 50 MHz. A cura di Costantino Cerrotta IC8TEM.
*HF propagation from your station, on a map, up to 50 MHz. By Costantino Cerrotta IC8TEM.*

## 1.2.2

**Corretto**
- **Zone lontane dietro un monte**: con il terreno reale acceso, oltre i 7000 km una direzione chiusa da un monte poteva risultare aperta, mentre una zona più vicina nella stessa direzione era chiusa. Il metodo di VOACAP per le grandi distanze prendeva un angolo appena sopra la cresta senza contare tutti i salti necessari. Ora ogni angolo paga tutti i salti e deve essere riflesso lungo tutto il percorso. Dove l'orizzonte è libero non cambia niente.

**Nuovo**
- **Il riquadro della mappa dice se il terreno è nel conto**: verso la destinazione si legge per esempio «Orizzonte 20°: toglie 30 dB in 15m», oppure «Terreno reale spento».
- **Antenne multibanda**: con [YA-NEC 1.11.5](https://github.com/ic8tem/YA-NEC/releases/tag/v1.11.5) «Esporta per YA-PROP» calcola insieme tutte le bande scelte, armoniche comprese. Con «Rotativa» accesa si punta il lobo migliore di ogni banda.

Il calcolo del terreno resta nel piano verticale verso la stazione: non conta l'onda che gira attorno al monte. L'antenna si suppone accordata. Guida: [docs/PROPAGAZIONE.md](https://github.com/ic8tem/YA-PROP/blob/main/docs/PROPAGAZIONE.md). I dati delle ionosonde GIRO (Lowell GIRO Data Center) hanno licenza CC BY-NC-SA 4.0: solo uso non commerciale. Note precedenti: [1.2.1](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.1), [1.2.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.0), [1.1.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.1.0), [1.0.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.0.0).

---

*Fixed: with real terrain on, areas beyond 7000 km behind a mountain could be shown as open while a nearer area in the same direction was closed. VOACAP's long-path method picked an angle just above the ridge without counting all the hops it needs; now every angle pays for all its hops and must be reflected along the whole path. Nothing changes where the horizon is clear. New: the map box shows how much the horizon takes away towards the destination, or that real terrain is off; with YA-NEC 1.11.5 "Export for YA-PROP" calculates all the chosen bands at once, harmonics included. GIRO data: CC BY-NC-SA 4.0, non-commercial use only.*

## Quale file / Which file

| Sistema / System | File |
|---|---|
| Windows 10/11 | `windows-x64-setup.exe` (o/or `-portatile.zip`) |
| Windows 7 SP1/8.1 | `windows7-x64-setup.exe`, `windows7-x86-setup.exe` (.NET Framework 4.8) |
| Linux | `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `.flatpak` |
| Mac (14+) | `mac-apple-silicon.dmg`, `mac-intel.dmg` |

I programmi non sono firmati da Microsoft né da Apple: al primo avvio Windows o macOS possono chiedere conferma.
*The programs are not signed by Microsoft or Apple: Windows or macOS may ask for confirmation on first launch.*
