# YA-PROP: note per chi continua il lavoro

Passaggio da una chat di Claude a Claude Code, 22/12/2026. Il programma è di Costantino Cerrotta IC8TEM: con lui si parla in italiano.

## Regole

- **Compilare su GitHub e pubblicare solo quando lo dice lui, espressamente.** Le compilazioni di controllo in locale finora sono state fatte senza chiedere. Un push su `main` non avvia niente: il workflow parte solo a mano, con un tag `v*` o dal ramo `release`.
- Due versioni con lo stesso codice comune: `src/YaProp` (Avalonia, .NET 10: Windows 10/11, Linux, Mac) e `src/YaProp7` (WinForms, .NET Framework 4.8: Windows 7/8.1). Ogni modifica va in tutte e due.
- Testi: la frase italiana nel codice è la chiave; traduzioni in 36 lingue in `src/YaProp.Core/Lang/` (`chiavi.txt` è l'elenco delle chiavi).
- Impostazioni e dati accanto al programma (`YA-PROP.ini`, cartella `Dati`), mai in AppData.
- Le aggiunte fatte di iniziativa di Claude si segnano nel codice con `(Claude, data)`.

## Richieste dell'autore (22/12/2026, parole sue)

1. «crea ya-prop, che è di fatto un YA-GT, senza la visualizzazione psk reporter»
2. «poi inserisci tutti i cluster che hai ricontrollato per YA-CONTEST, nella verifica della propagazione introduci anche DM4X. All'utente potrebbe interessare che succede in FT8 solo per capire come si sta sviluppando la propagazione»
3. «poi sarà importante effettuare le previsioni di voacap tradotte su mappa»
4. «da YA-NEC prendi i dati di HFTA per applicare le previsioni voacap ad un contesto personalizzato»

La 1 è fatta nel codice, con la lettura scritta sotto. **La 2, la 3 e la 4 non sono ancora iniziate**: è stato solo raccolto il materiale.

## Che cosa è stato fatto

- `10fee31` è la copia di YA-GT 1.4.0 (`ic8tem/ya-gt`, 3391417) con i soli nomi cambiati: `git diff 10fee31` mostra tutto quello che è cambiato dopo.
- Lettura data alla richiesta 1: via i fumetti "Chi mi sente" e "Chi sento io" da qualunque fonte. Gli spot restano come dato, non disegnato, per correggere la previsione. Senza fumetti da cliccare, la destinazione si sceglie cliccando un punto della mappa, una propria decodifica o una stazione del log, oppure scrivendo un locatore o un nominativo.
- Di serie sono accesi copertura VOACAP, KC2G, greyline, griglia e PSKReporter; spenti RBN, DM4X, DXMAPS e UDP, così il programma può stare aperto insieme a YA-GT (un cluster tiene un solo collegamento per nominativo; la porta UDP 2237 è una).
- Icona nuova (`tools/icona.py`). Setup con un `AppId` suo: quello copiato era di YA-GT e avrebbe fatto confondere i due programmi a Windows.

## Verificato e non verificato

- Verificato il 22/12/2026 su Linux: la versione Avalonia compila da zero (0 errori, avviso CS0162 in `Updater.cs`), parte, disegna la copertura, sceglie la destinazione con un clic e riempie la tabella, con dati di esempio. Il motore VOACAP dà 240 righe uguali su 240 contro DVOACAP (`tests/VoaTest`, compilato con .NET 10).
- **Mai compilata la versione per Windows 7** dopo le modifiche.
- KC2G, NOAA, PSKReporter e i cluster non erano raggiungibili dall'ambiente di lavoro: con dati veri non si è visto niente.
- Non guardati: Impostazioni, About, azimutale, tema notte, altre lingue, grandezza 80-150 %, pacchetti e workflow.

## Da fare: richieste nuove

Le proposte qui sotto sono di Claude, non ancora viste dall'autore.

**2. Cluster e FT8**
- L'elenco di YA-CONTEST (58 nodi) è già in `src/YaProp.Core/Assets/cluster.csv`, **non ancora collegato al programma** (i `.csproj` incorporano solo `Assets/*.txt`); guida e comandi per tipo di nodo in `docs/CLUSTER.md`. Viene da `ic8tem/YA-CONTEST`, ramo `claude/ya-contest-v0-1`, commit 8a03d52. I nodi risultavano raggiungibili dal controllo di dxcluster.info del 20/12/2026; nessuno è stato provato via telnet da Claude.
- Oggi i collegamenti sono fissi in `AppState.Start` (`AddFeed`): RBN 7000 e 7001, DM4X `dm4x.ddns.net:8500`, DXMAPS `dxmaps.com:7300`. Proposta: menu con i 58 nodi più due indirizzi propri, un nodo alla volta, comandi iniziali secondo il software (DX Spider `set/skimmer`; CC Cluster `set/skimmer`, `set/ft8`, `set/ft4`; AR-Cluster `SET DX FILTER …`).
- `ClusterParser.Parse` scarta gli spot che non riguardano il proprio nominativo. Per far vedere che cosa succede in FT8 serve una seconda raccolta: spot con un capo vicino alla stazione (raggio a scelta), contati per banda e zona del mondo, con la tendenza e accanto quello che prevede VOACAP. In tabella o riquadro, non come fumetti: quella visualizzazione è esclusa dalla richiesta 1. Le righe di DM4X portano tutti e due i locatori (`KN09tp<>JN70`) e l'SNR.

**3. VOACAP sulla mappa**
- C'è `PropCoverage` (`Prop/PropForecast.cs`): una banda, l'ora attuale, SNR e affidabilità su una griglia di 4°. Proposta: ora a scelta e animazione delle 24 ore; grandezza a scelta fra SNR, affidabilità, MUF e banda migliore; risultati tenuti in memoria per ora e banda.

**4. HFTA da YA-NEC**
- `Prop/Terrain.cs` è già il calcolo "terreno reale" di YA-NEC, con antenne semplificate e Copernicus GLO-30, e vale per la tabella e per la copertura.
- In YA-NEC (`main`, 5e2365b) ci sono in più: il lobo dal modello NEC, esportabile con «Esporta CSV» in Terreno reale (colonne `elevazione_gradi;reale_dBi;piatto_dBi;spazio_libero_dBi`, elevazione 0-180° a passi di 0,25°; frequenza, azimut e altezza nella prima riga), il DEM TINITALY 10 m, la quota del sito scritta a mano, i tipi di suolo, la rugosità del mare. File: `src/Engine/TerrenoReale.cs`, `src/Engine/Dem.cs`, `src/UI/MainWindow.TerrenoReale.cs`.
- Proposta: importare quei CSV come antenna della banda; all'azimut del file si usa il lobo reale, agli altri azimut si ricalcola il terreno partendo dal lobo in spazio libero. Il CSV non dice la polarizzazione: va chiesta. Aggiungere TINITALY e la quota a mano.
- Bozzetti già approvati per YA-NEC, utili come aspetto: `doc/bozzetti_approvati/Terreno_reale_HFTA_rev2_18-11-2026.html` (lobo polare con gli spicchi degli angoli di arrivo) e `Angoli_di_arrivo_mondo_18-11-2026.html`.
- Per controllare gli angoli calcolati dal motore di YA-PROP: tabelle `.PRN` fatte con voacapl nel ramo `angoli-dati` di YA-NEC (Capri e distretti italiani verso 9 zone).

## Da fare: completare la 1.0.0

1. Finestra di avvio: il sottotitolo è tagliato a destra (`StartWindow.cs`, larghezza massima dell'etichetta circa 380; guardare anche quella di `YaProp7`).
2. Traduzioni: `python3 tools/chiavi.py .` elenca le chiavi non più usate (da togliere, tranne «Mia decodifica») e le frasi senza traduzione. Le frasi nuove sono 16, fra cui quelle su destinazione, spot per la correzione e ascolto UDP; nel suggerimento della copertura «Colori della legenda» sostituisce «Colori come i fumetti». Controllare i suffissi attaccati al nome dopo il cambio da YA-GT a YA-PROP (turco, ungherese, coreano).
3. `Credits.cs`: aggiungere YA-GT a «Codice ripreso da…», con le traduzioni.
4. README e note di versione completi: quelli attuali sono provvisori (i testi di YA-GT da cui partire sono in `10fee31`). Fotografie vere del programma.
5. Pacchetti: `installer/homebrew/Casks/ya-prop.rb` ha ancora versione e impronte di YA-GT 1.3.1; testi di Flatpak, `Info.plist` e `installer/gestori/genera.py` da riscrivere; in `YA-PROP.iss` la pulizia della cartella `bin` non serve.
6. Workflow: adeguare le fotografie al giro di prova di 6 passi (`MainWindow.StartTour`); valutare il lavoro FreeBSD del ramo `freebsd-sperimentale` di YA-GT.
7. Aggiornamento automatico firmato: l'autore deve aggiungere da sé il segreto `UPDATE_SIGNING_KEY` in questo repository (la chiave pubblica nel codice è la stessa di YA-GT).
8. Prove: versione Windows 7, finestre e lingue non ancora guardate.

## Compilare e provare in locale

- Con NuGet raggiungibile: `dotnet build src/YaProp/YaProp.csproj -c Release` (SDK .NET 10).
- Senza NuGet (per esempio in una sessione cloud): `gh release download v1.3.1 -R ic8tem/ya-gt -p 'YA-GT-1.3.1-linux-x64.tar.gz'`, estrarlo e poi `dotnet build tools/prova-locale/prova-locale.csproj -c Release -p:R=/percorso/della/cartella/YA-GT`.
- Fotografie sotto Linux (Xvfb, xdotool, ImageMagick): `tools/prova-locale/clic.sh <cartella> YA-PROP <uscita> "16:clic 480 330" "24:foto mappa"`. Variabili: `YAPROP_SKIPSTART=1` salta la finestra di avvio, `YAPROP_DEMO=1` mette dati di esempio, `YAPROP_MAXIMIZED=1` finestra intera, `YAPROP_TOUR=<secondi>` giro automatico.
