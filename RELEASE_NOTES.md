**YA-PROP**: la propagazione HF dalla tua stazione, su mappa, fino ai 50 MHz. A cura di Costantino Cerrotta IC8TEM.
*HF propagation from your station, on a map, up to 50 MHz. By Costantino Cerrotta IC8TEM.*

## 1.1.0

- **La mappa tiene conto di come si arriva adesso**: gli SNR misurati dagli spot FT8 fra le stazioni vicine a te e il resto del mondo (PSKReporter e i cluster) correggono la previsione con una media pesata, zona per zona. Se gli spot arrivano dove il modello dava la banda chiusa, la mappa si apre. Passando il mouse si leggono valori misurati e previsti.
- **Orizzonte a 360°**: quanto cielo copre il terreno in ogni direzione, con i monti fino a 100 km, e quanti dB toglie verso ogni zona del mondo sulla banda scelta. Con il terreno reale acceso, i monti lontani entrano anche nella previsione.
- **Opzioni della stazione generali**: antenna, altezza, suolo, modo, potenza, rumore, terreno e locatore preciso stanno nel fascione a sinistra e valgono per tutto il programma. Un avviso ricorda di scrivere il locatore a 8 o 10 caratteri quando il terreno reale è acceso.

Guida: [docs/PROPAGAZIONE.md](https://github.com/ic8tem/YA-PROP/blob/main/docs/PROPAGAZIONE.md). I dati delle ionosonde GIRO (Lowell GIRO Data Center) hanno licenza CC BY-NC-SA 4.0: solo uso non commerciale. Per tutto il resto vedi le [note della 1.0.0](https://github.com/ic8tem/YA-PROP/releases/tag/v1.0.0).

---

*Maps now follow what is really being heard: SNR reports of FT8 spots between stations near you and the rest of the world correct the forecast with a weighted mean, area by area. New 360° horizon view: terrain obstruction in every direction, with mountains up to 100 km, and the loss towards each world area. Station options (antenna, height, ground, mode, power, noise, terrain, exact locator) are now in the left panel and apply to the whole program. GIRO data: CC BY-NC-SA 4.0, non-commercial use only.*

## Quale file / Which file

| Sistema / System | File |
|---|---|
| Windows 10/11 | `windows-x64-setup.exe` (o/or `-portatile.zip`) |
| Windows 7 SP1/8.1 | `windows7-x64-setup.exe`, `windows7-x86-setup.exe` (.NET Framework 4.8) |
| Linux | `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `.flatpak` |
| Mac (14+) | `mac-apple-silicon.dmg`, `mac-intel.dmg` |

I programmi non sono firmati da Microsoft né da Apple: al primo avvio Windows o macOS possono chiedere conferma.
*The programs are not signed by Microsoft or Apple: Windows or macOS may ask for confirmation on first launch.*
