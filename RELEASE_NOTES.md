**YA-PROP**: la propagazione HF dalla tua stazione, su mappa, fino ai 50 MHz. A cura di Costantino Cerrotta IC8TEM.
*HF propagation from your station, on a map, up to 50 MHz. By Costantino Cerrotta IC8TEM.*

## 1.2.1

**Corretto**
- **Ombra dei monti vicini**: con il terreno reale acceso, le direzioni dietro un monte entro 5 km risultavano ancora troppo aperte. Prima il monte contava come una lama sottile; ora il programma segue l'onda lungo il profilo vero, con il pendio e la larghezza della cima. A 14 MHz, con un orizzonte di 15° e un segnale che arriva a 6°, la perdita passa da 15 a circa 24 dB. Dove l'orizzonte è libero non cambia niente.
- Vale per la mappa, la tabella, «Terreno e lobi…» e la tabella dell'orizzonte. Restano come sono i vecchi CSV di YA-NEC, entro 5° dalla loro direzione: portano già il terreno calcolato da YA-NEC.

**YA-NEC**: «Esporta per YA-PROP» è uscito con [YA-NEC 1.11.4](https://github.com/ic8tem/YA-NEC/releases/tag/v1.11.4).

Il calcolo resta nel piano verticale verso la stazione: non conta l'onda che gira attorno al monte. Guida: [docs/PROPAGAZIONE.md](https://github.com/ic8tem/YA-PROP/blob/main/docs/PROPAGAZIONE.md). I dati delle ionosonde GIRO (Lowell GIRO Data Center) hanno licenza CC BY-NC-SA 4.0: solo uso non commerciale. Note precedenti: [1.2.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.2.0), [1.1.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.1.0), [1.0.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.0.0).

---

*Fixed: with real terrain on, directions behind a mountain within 5 km were still shown as too open. The mountain was treated as a thin knife edge; the wave is now followed along the real terrain profile, including the slope and the width of the summit. At 14 MHz, with a 15° horizon and a signal arriving at 6°, the loss goes from 15 to about 24 dB. Nothing changes where the horizon is clear. "Export for YA-PROP" is now available in YA-NEC 1.11.4. GIRO data: CC BY-NC-SA 4.0, non-commercial use only.*

## Quale file / Which file

| Sistema / System | File |
|---|---|
| Windows 10/11 | `windows-x64-setup.exe` (o/or `-portatile.zip`) |
| Windows 7 SP1/8.1 | `windows7-x64-setup.exe`, `windows7-x86-setup.exe` (.NET Framework 4.8) |
| Linux | `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `.flatpak` |
| Mac (14+) | `mac-apple-silicon.dmg`, `mac-intel.dmg` |

I programmi non sono firmati da Microsoft né da Apple: al primo avvio Windows o macOS possono chiedere conferma.
*The programs are not signed by Microsoft or Apple: Windows or macOS may ask for confirmation on first launch.*
