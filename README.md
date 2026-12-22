# YA-PROP

**[English below](#english)** · Programma in sviluppo: non c'è ancora una versione pubblicata.

YA-PROP mostra su una mappa a livelli la propagazione HF dalla tua stazione, calcolata con VOACAP. Nasce da [YA-GT](https://github.com/ic8tem/ya-gt), senza la visualizzazione degli spot di PSKReporter (chi mi sente, chi sento io): qui gli spot servono solo a confrontare e correggere la previsione.

A cura di **Costantino Cerrotta • IC8TEM** — ccerrotta@gmail.com · ic8tem@gmail.com · [qrz.com/db/ic8tem](https://www.qrz.com/db/ic8tem) · [ko-fi.com/ic8tem](https://ko-fi.com/ic8tem)

## Che cosa c'è adesso nei sorgenti

- **Copertura VOACAP sulla mappa**: SNR previsto dalla stazione a tutto il mondo per la banda scelta e l'ora attuale, con modo, potenza, antenna e rumore impostati.
- **Previsione verso una destinazione**: si clicca un punto della mappa o si scrive un locatore o un nominativo; tabella di 24 ore UTC per le bande da 160 a 10 m con affidabilità, SNR, MUF e banda migliore, via corta e via lunga.
- **La mia antenna**: antenne pronte, una per banda, file d'antenna VOACAP, le 71 antenne di VOACAP; sul suolo piatto o sul terreno reale (calcolo alla HFTA di YA-NEC su Copernicus GLO-30).
- **Indici del giorno e confronto con gli spot**: eSSN di KC2G, Kp del NOAA, correzione con gli spot dell'ultima ora.
- **Altri livelli**: MUF e foF2 di KC2G, greyline, aurora NOAA, griglia Maidenhead, quadrati LoTW e dei log, le proprie decodifiche UDP.

## In preparazione

Elenco dei cluster DX fra cui scegliere, attività FT8 per banda (anche da DM4X) per vedere come si sviluppa la propagazione, previsioni VOACAP sulla mappa per ogni ora, dati HFTA da YA-NEC per una previsione su misura della propria stazione.

## Licenza

GNU GPL versione 3 (come YA-GT, LIVETROPOVHF e YA-NEC, da cui riprende codice). Copyright © 2026 Costantino Cerrotta IC8TEM.

## Riconoscimenti

PSKReporter (Philip Gladstone N1DQ) · Reverse Beacon Network · cluster DM4X · DXMAPS (EA6VQ) · prop.kc2g.com (Andrew Rodland KC2G) · NOAA SWPC (OVATION Prime, SSN, Kp) · DVOACAP (Alex Shovkoplyas VE3NEA, MIT, licenza in `licenses/DVOACAP-MIT.txt`) · terreno reale alla HFTA (R. D. Straw N6BV) da [YA-NEC](https://github.com/ic8tem/YA-NEC) · Copernicus DEM GLO-30 (© DLR e.V. 2010-2014 e © Airbus Defence and Space GmbH 2014-2018, forniti nell'ambito di COPERNICUS dall'Unione Europea e dall'ESA) · VOACAP (NTIA/ITS) e voacapl (Jim Watson M0DNS) · ARRL LoTW · QLog (Ladislav Foldyna OK1MLG) · Log4OM (Daniele Pistollato IW3HMH) · protocollo UDP di WSJT-X (K1JT e WSJT Development Group), JTDX, MSHV (LZ2HV) · CALL3.TXT: WSJT-X Improved (DG2YCB), W7GJ, JTDX, MSHV-IC8TEM, LIVETROPOVHF · G7VRD · cty.dat (AD1C) · Natural Earth · carattere Inter (SIL OFL 1.1) · Avalonia UI, MQTTnet, Microsoft.Data.Sqlite. Codice ripreso da [YA-GT](https://github.com/ic8tem/ya-gt), LIVETROPOVHF e LoTW Grid Map v2 (IC8TEM). Idee della base comune dei programmi IC8TEM (impostazioni, aggiornamenti, errori di rete, riconnessione, schermi piccoli) da [JTDX-VU](https://github.com/vu2cpl/jtdx-vu) e [MSHV per macOS](https://github.com/vu2cpl/mshv-macos-port) di Manoj Kumar R **VU2CPL** (GPLv3): sono idee, il codice è scritto da capo.

---

<a id="english"></a>
## English

Work in progress: there is no published release yet.

YA-PROP shows the HF propagation from your station on a layered map, computed with VOACAP. It comes from [YA-GT](https://github.com/ic8tem/ya-gt), without the PSKReporter spot display (who hears me, who I hear): here spots are only used to check and correct the forecast.

**In the sources today:** VOACAP coverage map for the chosen band at the current hour · forecast to a destination (click the map, or type a locator or a callsign): 24 UTC hours, 160-10 m, reliability, SNR, MUF, best band, short and long path · your antenna (ready-made, one per band, VOACAP files, the 71 VOACAP antennas) over flat ground or real terrain (YA-NEC's HFTA-style calculation on Copernicus GLO-30) · daily eSSN and Kp, correction with the last-hour spots · KC2G MUF/foF2, greyline, NOAA aurora, Maidenhead grid, LoTW and log squares, your UDP decodes.

**Being prepared:** a list of DX clusters to choose from, FT8 activity per band (DM4X included), VOACAP maps for every hour, HFTA data from YA-NEC.

By **Costantino Cerrotta • IC8TEM**. GNU GPL version 3. Credits as listed above.
