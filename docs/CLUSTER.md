# Cluster DX con skimmer (CW / RTTY / FT8)

> Elenco e ricerca vengono da YA-CONTEST (ramo `claude/ya-contest-v0-1`, 8a03d52).

## Come si usa in YA-PROP

Gli spot non si vedono sulla mappa: servono a correggere la previsione con l'ultima ora e a contare l'attività FT8 dei dintorni (vedi [PROPAGAZIONE.md](PROPAGAZIONE.md)).

Nel riquadro a sinistra, sotto «Spot: correzione e attività FT8», la casella **«Cluster DX, a scelta:»** apre il collegamento con il nodo scelto nel menu. Di serie è spenta. Nel menu ci sono:

- DXMAPS (`dxmaps.com:7300`), che è la scelta iniziale;
- i 58 nodi dell'elenco;
- due indirizzi propri, da scrivere con «Indirizzi miei…» come `host:porta` (senza la porta vale 7300), con i comandi da mandare dopo il collegamento separati da `;`.

Si usa un nodo alla volta e il collegamento usa il proprio nominativo. DM4X (`dm4x.ddns.net:8500`) e la Reverse Beacon Network hanno caselle loro. Se la casella RBN è accesa, i due indirizzi `telnet.reversebeacon.net` del menu non si collegano una seconda volta.

La casella **«Rete skimmer»** accende o spegne gli spot automatici, con i comandi del programma del nodo:

| Programma del nodo | Accesa | Spenta |
|---|---|---|
| DX Spider | `set/skimmer` | `unset/skimmer` |
| CC Cluster | `set/skimmer`, `set/ft8`, `set/ft4` | `set/noskimmer`, `set/noft8`, `set/noft4` |
| AR-Cluster | `set dx filter` | `set dx filter not skimmer` |
| DXMAPS | `set/skimmer` | `set/noskimmer` |
| RBN e Skimmer Server | nessun comando: portano solo spot automatici | nessun comando |
| Indirizzi propri | i comandi scritti dall'utente | i comandi scritti dall'utente |

I nodi non sono stati provati uno per uno con un collegamento telnet: lo stato viene dal controllo di dxcluster.info del 20/12/2026.

## File dati

`src/YaProp.Core/Assets/cluster.csv`, incorporato nel programma e letto da `src/YaProp.Core/ClusterCatalog.cs` (UTF-8, separatore `;`, prima riga commento `#`).

```
nome;indirizzo;software;skimmer;zona;note
```

- `indirizzo` = `host:porta` (telnet in chiaro)
- `software`: dall'inizio di questo nome il programma ricava i comandi della tabella qui sopra
- `skimmer`: il tipo di spot skimmer che il nodo trasporta. Nell'elenco attuale compaiono `cw+rtty`, `cw`, `ft8`; `no` vorrebbe dire nessuno. Quando il gestore non lo dichiara, il valore è **dedotto** e la colonna `note` lo dice.
- `zona` = `WW` (mondiale), oppure continente/paese (`I`, `EU/DL`, `NA/W`, `AS/JA` …)
- Ordine: prima i server RBN, poi i nodi italiani, poi quelli europei, infine il resto del mondo.

DXMAPS non è nel file: è aggiunto dal codice.

## Come è stata costruita (2026-12-20)

1. **Reverse Beacon Network**, pagina ufficiale *Telnet servers*
   (reversebeacon.net/pages/Telnet+servers+30):
   - `telnet.reversebeacon.net:7000` porta spot **CW e RTTY**.
   - `telnet.reversebeacon.net:7001` porta spot **FT8**. Fonti terze dicono che porta anche FT4.
   - Sono relay senza filtri: RBN stessa consiglia di collegarsi a un cluster "retail" che li ridistribuisce.
2. **dxcluster.info**: directory di 388 nodi attivi, scaricata in CSV. Ha la colonna
   *Skimmer* (Also/Only/No) e una **verifica telnet giornaliera** (stato del 20-12-2026, 09:30 UTC).
   Sono stati tenuti solo i nodi con skimmer (`Also`/`Only`) che risultavano raggiungibili
   quel giorno. Sono stati esclusi i nodi su AMPRNet (indirizzi 44.x), perché la directory non li verifica.
3. **DXLab Wiki, CollectingSpotsRBN**: tabella dei cluster noti per portare spot RBN,
   con colonne CW+RTTY / FT4 / FT8 e comandi per AR-Cluster, CC Cluster e DXSpider.
4. **NG3K, Telnet Access to DX Clusters and RBN**: note dei sysop ("CW Skimmer",
   "Skimmer capable", "CW RTTY Skimmer" …).

Nota sulla verifica: dalla macchina dove è stata preparata la lista non si può aprire una
connessione TCP diretta. Il proxy di rete lascia passare solo HTTPS. Per questo i banner telnet
**non** sono stati letti di persona. Lo stato "raggiungibile" viene dal controllo giornaliero
di dxcluster.info. Il software indicato è quello dichiarato dalle fonti. Dove le fonti non concordano,
la colonna `note` lo segnala (W3LPL, W4MYA, porte di AE5E e WD4IXD).

## Quale scegliere

Per YA-PROP conta soprattutto la riga FT8/FT4; le righe sui contest vengono da YA-CONTEST.

| Attività | Scelta consigliata |
|---|---|
| Contest **CW** | Un nodo con skimmer CW: un nodo italiano o europeo vicino (es. IQ8DO-6, S50CLX, DA0BCC-7, OE9XFP). Il feed RBN puro va bene solo con un buon filtro lato programma. |
| Contest **RTTY** | `telnet.reversebeacon.net:7000` porta anche RTTY (confermato dalla pagina RBN). Sui cluster serve abilitare RTTY (CC Cluster: `SET/SKIMMER`; DXSpider: `SET/SKIMMER CW RTTY`). |
| **FT8/FT4** | `telnet.reversebeacon.net:7001`, oppure un cluster con `SET/FT8` / `SET/FT4` (CC Cluster) o `SET/SKIMMER FT8 FT4` (DXSpider). |
| Solo spot "umani" | Un qualsiasi cluster con lo skimmer disattivato (`SET/NOSKIMMER`, `UNSET/SKIMMER`). |

In contest il flusso RBN è enorme, centinaia di spot al minuto. Meglio usare un nodo
vicino, con filtri lato server per banda, modo e continente degli skimmer.

## Comandi tipici

Comandi dei tre programmi, utili per gli indirizzi propri. Quelli che YA-PROP manda da sé sono nella tabella in cima.

### CC Cluster (VE7CC)
| Comando | Effetto |
|---|---|
| `SET/SKIMMER` | abilita spot RBN CW, RTTY e PSK |
| `SET/NOSKIMMER` | disabilita tutti gli spot RBN |
| `SET/NOCW` / `SET/NORTTY` / `SET/NOPSK` | toglie solo quel modo dagli spot RBN |
| `SET/FT8` / `SET/NOFT8` | abilita/disabilita spot RBN FT8 |
| `SET/FT4` / `SET/NOFT4` | abilita/disabilita spot RBN FT4 |

### DXSpider
| Comando | Effetto |
|---|---|
| `SET/SKIMMER` | abilita spot RBN |
| `SET/SKIMMER CW` | solo CW |
| `SET/SKIMMER CW RTTY` | CW e RTTY |
| `SET/SKIMMER FT8 FT4` | FT8 e FT4 |
| `UNSET/SKIMMER` | disabilita spot RBN |

DXSpider aggiunge nelle note dello spot il numero di skimmer che hanno sentito la stazione.

### AR-Cluster v6
| Comando | Effetto |
|---|---|
| `SET DX FILTER` | tutti gli spot, RBN compresi |
| `SET DX FILTER NOT SKIMMER` | esclude gli spot RBN |
| `SET DX FILTER SKIMMER` | solo spot RBN |
| `SET DX FILTER SKIMVALID` | solo spot RBN validati |
| `SET DX FILTER NOT SKIMBUSTED` | esclude i nominativi "busted" |
| `SET DX FILTER NOT SKIMQSY` | esclude i QSY |

Gli spot da skimmer hanno il nominativo dello spotter che finisce con `-#`.

## Nodi esclusi perché non raggiungibili (stato dxcluster.info, 20-12-2026)

| Nodo | Indirizzo | Note |
|---|---|---|
| IZ0AWG-6 | dxc.iz0awg.net:7300 | skimmer, timeout da 2 giorni |
| IV3BVK-5 | paolettopn.hopto.org:9000 | skimmer, non raggiungibile dal 19-12 |
| F4BWT-3 | 82.64.40.245:7300 | skimmer, non raggiungibile dal 19-12 |
| HG8PRC | 85.90.180.26:8000 | skimmer, non raggiungibile da 7 giorni |
| K0MVH-1 | dxcluster.k0mvh.io:7300 | skimmer, 4 giorni |
| RC3C-2 | dxc.rc3c.ru:17300 | skimmer, 3 giorni |
| W9TY-1 | dxc.metrodxclub.com:7300 | skimmer, 1 giorno |
| 9M2PJU-2 | 9m2pju.hamradio.my:7300 | timeout (nodo senza skimmer) |
| IQ8PQ-6, IQ8RB-6, IR4U-6, IW8PGT-9 | vari | nodi italiani senza skimmer, giù da 8 giorni |

Nodi su AMPRNet esclusi (non verificati, raggiungibili solo via rete 44): CS5LX-6, DB0SKF,
ED1ZAJ-5, F4BWT-7, IV3JDV-6.

## Aggiornare la lista

Il CSV completo è scaricabile da `https://www.dxcluster.info/telnet/DXCLUSTER_NODES.CSV`
(colonne *Skimmer*, *LastActive*, *DaysInactive*). La pagina di stato è
`https://www.dxcluster.info/telnet/status.php`. Ricontrollare almeno una volta l'anno:
gli indirizzi dinamici (dyndns, no-ip, ddns) cambiano spesso.
