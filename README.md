# YA-PROP

**[English below](#english)** · [Scarica l'ultima versione](https://github.com/ic8tem/YA-PROP/releases/latest): Windows 10/11, Windows 7/8.1, Linux, Mac.

YA-PROP mostra su una mappa a livelli la propagazione HF dalla tua stazione, calcolata con VOACAP. Nasce da [YA-GT](https://github.com/ic8tem/ya-gt), senza la visualizzazione degli spot di PSKReporter (chi mi sente, chi sento io): qui gli spot servono solo a confrontare e correggere la previsione.

A cura di **Costantino Cerrotta • IC8TEM** — ccerrotta@gmail.com · ic8tem@gmail.com · [qrz.com/db/ic8tem](https://www.qrz.com/db/ic8tem) · [ko-fi.com/ic8tem](https://ko-fi.com/ic8tem)

![La mappa di YA-PROP](docs/screenshots/mappa.png)

## Che cosa fa

- **Mappa della previsione**: qualità della propagazione per banda (stazione di riferimento, 100 W e antenna isotropa), «Dove arrivo io» con la propria antenna, altezza, potenza e modo, SNR, affidabilità, banda migliore, MUF per zona del mondo. Ora UTC a scelta e animazione delle 24 ore. Linguetta «Mappe per banda» con tutte le bande insieme.
- **Strato Es**: foEs, MUF Es e probabilità a 50 MHz, dalle statistiche del mese corrette con le ionosonde GIRO.
- **Previsione verso una destinazione**: si clicca un punto della mappa o si scrive un locatore o un nominativo; tabella di 24 ore UTC per le bande da 160 a 10 m con affidabilità, SNR, MUF e banda migliore, via corta, via lunga o le due a confronto, e a parte lo strato Es. Ora UTC e ora locale.
- **La mia antenna**: antenne pronte, una per banda (anche fissa o rotativa), file d'antenna VOACAP, le 71 antenne di VOACAP, lobi importati da YA-NEC; sul suolo piatto o sul terreno reale (calcolo alla HFTA di YA-NEC su Copernicus GLO-30), con la quota del sito anche scritta a mano.
- **Attività FT8**: coppie di stazioni sentite nei dintorni, per banda e zona del mondo, con la tendenza e accanto la previsione. Fonti: PSKReporter, RBN, DM4X e un cluster scelto fra i 58 dell'elenco, DXMAPS e due indirizzi propri ([docs/CLUSTER.md](docs/CLUSTER.md)).
- **Attività CW**: la stessa tabella con gli spot della Reverse Beacon Network.
- **Chi mi sente**: elenco delle stazioni che ti hanno ricevuto nell'ultima ora, con frequenza, SNR ricevuto e previsto, distanza, azimut e fonte; a scelta, anche sulla mappa.
- **Banda e modo dalla radio**: con «Auto» il programma segue NBMODES, WSJT-X, JTDX o MSHV (UDP), Log4OM 2, OmniRig o rigctld. Se lo accendi, un clic su una stazione della mappa sintonizza la radio, mai in trasmissione.
- **Orizzonte a 360°**: ostacoli del terreno in ogni direzione, con i monti fino a 100 km, e la perdita verso ogni zona del mondo.
- **Indici del giorno e confronto con gli spot**: eSSN di KC2G o, se manca, delle ionosonde GIRO; Kp del NOAA; correzione con gli spot dell'ultima ora, i miei e quelli FT8 delle stazioni dei dintorni (media pesata, zona per zona).
- **Altri livelli**: MUF e foF2 di KC2G, ionosonde GIRO, greyline, aurora NOAA, quadrati LoTW e dei log, le proprie decodifiche UDP.
- **Mappa**: Mercatore, un solo mondo centrato sulla stazione, o azimutale; confini sempre visibili, quadrati WWL a scelta, etichette dei paesi DXCC, delle call area e dei gruppi IOTA (l'elenco IOTA si scarica a parte da iota-world.org). Fascione delle opzioni ridimensionabile.

Il programma riguarda l'HF e si ferma ai 50 MHz. Che cosa vuol dire ogni mappa, con le soglie e i limiti: **[guida alle mappe della propagazione](docs/PROPAGAZIONE.md)**.

![La previsione verso una stazione](docs/screenshots/propagazione.png)

## Licenza

GNU GPL versione 3 (come YA-GT, LIVETROPOVHF e YA-NEC, da cui riprende codice). Copyright © 2026 Costantino Cerrotta IC8TEM.

## Riconoscimenti

PSKReporter (Philip Gladstone N1DQ) · Reverse Beacon Network · cluster DM4X · DXMAPS (EA6VQ) · elenco dei cluster da YA-CONTEST (IC8TEM), ricavato da dxcluster.info, RBN, DXLab Wiki e NG3K · prop.kc2g.com (Andrew Rodland KC2G) · ionosonde: Global Ionospheric Radio Observatory (GIRO), Lowell GIRO Data Center, dati con licenza CC BY-NC-SA 4.0, solo uso non commerciale (Reinisch B.W., Galkin I.A., «Global Ionospheric Radio Observatory (GIRO)», Earth Planets Space 63, 377-381, 2011) · [hfcast-engine](https://github.com/jonathanmcsweet/hfcast-engine) (jonathanmcsweet, Apache-2.0): solo l'idea del numero di macchie effettivo del giorno dalle ionosonde, nessun codice copiato · NOAA SWPC (OVATION Prime, SSN, Kp) · DVOACAP (Alex Shovkoplyas VE3NEA, MIT, licenza in `licenses/DVOACAP-MIT.txt`) · terreno reale alla HFTA (R. D. Straw N6BV) da [YA-NEC](https://github.com/ic8tem/YA-NEC) · Copernicus DEM GLO-30 (© DLR e.V. 2010-2014 e © Airbus Defence and Space GmbH 2014-2018, forniti nell'ambito di COPERNICUS dall'Unione Europea e dall'ESA) · VOACAP (NTIA/ITS) e voacapl (Jim Watson M0DNS) · ARRL LoTW · QLog (Ladislav Foldyna OK1MLG) · Log4OM (Daniele Pistollato IW3HMH) · protocollo UDP di WSJT-X (K1JT e WSJT Development Group), JTDX, MSHV (LZ2HV) · CALL3.TXT: WSJT-X Improved (DG2YCB), W7GJ, JTDX, MSHV-IC8TEM, LIVETROPOVHF · G7VRD · cty.dat (AD1C) · call area dal sito di [Tim Makins EI8IC](https://www.mapability.com/ei8ic/) (testi e coordinate nostri) · gruppi IOTA di Islands On The Air, non inclusi · Natural Earth · carattere Inter (SIL OFL 1.1) · Avalonia UI, MQTTnet, Microsoft.Data.Sqlite. Codice ripreso da [YA-GT](https://github.com/ic8tem/ya-gt), YA-NEC, E-LAYER ANALYZER (ionosonde GIRO), LIVETROPOVHF e LoTW Grid Map v2 (IC8TEM). Idee della base comune dei programmi IC8TEM (impostazioni, aggiornamenti, errori di rete, riconnessione, schermi piccoli) da [JTDX-VU](https://github.com/vu2cpl/jtdx-vu) e [MSHV per macOS](https://github.com/vu2cpl/mshv-macos-port) di Manoj Kumar R **VU2CPL** (GPLv3): sono idee, il codice è scritto da capo.

---

<a id="english"></a>
## English

[Download the latest release](https://github.com/ic8tem/YA-PROP/releases/latest): Windows 10/11, Windows 7/8.1, Linux, Mac.

YA-PROP shows the HF propagation from your station on a layered map, computed with VOACAP. It comes from [YA-GT](https://github.com/ic8tem/ya-gt), without the PSKReporter spot display as the main view: here spots are used to check and correct the forecast, and to list who hears you.

**What it does:** forecast maps: propagation quality per band (reference station, 100 W and isotropic antenna), "where I get to" with your own antenna, height, power and mode, SNR, reliability, best band, MUF by world area; any UTC hour and a 24-hour animation; a tab with all bands side by side · sporadic E: foEs, Es MUF and probability at 50 MHz, from monthly statistics corrected with GIRO ionosondes · forecast to a destination (click the map, or type a locator or a callsign): 24 UTC hours, 160-10 m, reliability, SNR, MUF, best band, short path, long path or both compared, UTC and local time · your antenna (ready-made, one per band, fixed or rotatable, VOACAP files, the 71 VOACAP antennas, lobes imported from YA-NEC) over flat ground or real terrain (YA-NEC's HFTA-style calculation on Copernicus GLO-30) · FT8 and CW activity around your station by band and world area, from PSKReporter, RBN, DM4X or a DX cluster of your choice (58 listed nodes, DXMAPS, two addresses of your own) · daily eSSN and Kp, correction with the last-hour spots, yours and those of nearby FT8 stations (weighted mean, area by area) · 360° terrain horizon with mountains up to 100 km · KC2G MUF/foF2, GIRO ionosondes, greyline, NOAA aurora, LoTW and log squares, your UDP decodes · "Who hears me" list with frequency, received and predicted SNR, distance, azimuth and source, also on the map if you wish · band and mode read from NBMODES, WSJT-X, JTDX or MSHV (UDP), Log4OM 2, OmniRig or rigctld · Mercator, single-world or azimuthal map, borders always on, optional WWL squares, labels for DXCC entities, call areas and IOTA groups (the IOTA list is downloaded separately from iota-world.org).

HF only, up to 50 MHz. Guide to the maps, with thresholds and limits (in Italian): [docs/PROPAGAZIONE.md](docs/PROPAGAZIONE.md).

**Being prepared:** translations of the new texts, testing, packages.

By **Costantino Cerrotta • IC8TEM**. GNU GPL version 3. Credits as listed above.
