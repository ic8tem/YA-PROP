# YA-PROP: note per chi continua il lavoro

Passaggio da una chat di Claude a Claude Code, 22/12/2026. Il programma è di Costantino Cerrotta IC8TEM: con lui si parla in italiano.

## Regole

- **Compilare su GitHub e pubblicare solo quando lo dice lui, espressamente.** Le compilazioni di controllo in locale finora sono state fatte senza chiedere. Un push su `main` non avvia niente: il workflow parte solo a mano, con un tag `v*` o dal ramo `release`.
- Due versioni con lo stesso codice comune: `src/YaProp` (Avalonia, .NET 10: Windows 10/11, Linux, Mac) e `src/YaProp7` (WinForms, .NET Framework 4.8: Windows 7/8.1). Ogni modifica va in tutte e due.
- Testi: la frase italiana nel codice è la chiave; traduzioni in 37 lingue (con lo sloveno, aggiunto il 23/12/2026) in `src/YaProp.Core/Lang/` (`chiavi.txt` è l'elenco delle chiavi).
- Impostazioni e dati accanto al programma (`YA-PROP.ini`, cartella `Dati`), mai in AppData.
- Le aggiunte fatte di iniziativa di Claude si segnano nel codice con `(Claude, data)`.

## Richieste dell'autore (22/12/2026, parole sue)

1. «crea ya-prop, che è di fatto un YA-GT, senza la visualizzazione psk reporter»
2. «poi inserisci tutti i cluster che hai ricontrollato per YA-CONTEST, nella verifica della propagazione introduci anche DM4X. All'utente potrebbe interessare che succede in FT8 solo per capire come si sta sviluppando la propagazione»
3. «poi sarà importante effettuare le previsioni di voacap tradotte su mappa»
4. «da YA-NEC prendi i dati di HFTA per applicare le previsioni voacap ad un contesto personalizzato»

5. «questo programma deve avere uno scopo preciso: essere usato in HF ed al massimo in 50MHz, non di più»
6. «mi serve il calcolo delle foes»; «mi serve la materia delle ionosonde giro da e-layer analyzer»; «mi serve capire se hai dei modelli per la MUF nello strato F»
7. «mi aspetto una mappa per banda della qualità della propagazione, poi mi aspetto una mappa in cui mi indichi anche dove posso verosimilmente arrivare indicando antenna, altezza, potenza e modo di emissione»; «poi se sai anche realizzare una mappa per la MUF che raggiungo per zone»
8. «puoi creare un fascione laterale a sinistra con le opzioni, ridimensionabile. nelle opzioni metti mappa mercatore o azimutale, sempre confini geografici, opzionale quadrati WWL. da YA-CONTEST puoi anche tentare il riconoscimento delle IOTA, indicare con delle "label" i paesi DXCC e magari dove ci sono le call-area per paese, dove riconoscibili»; «per i dati usa il sito di Ei8IC»

Sue scelte: attività FT8 come riquadro riassuntivo, niente fumetti; mappa VOACAP con cursore dell'ora e 24 ore, MUF, banda migliore, SNR e affidabilità; HFTA importato da YA-NEC e, per chi non lo usa, calcolo del terreno con Copernicus GLO-30.

9. «per la mia posizione riesci a calcolare anche le occlusioni dell'orizzonte?» e, alla proposta di un grafico a 360°, «si»: fatto (`Prop/Horizon.cs`), dopo la 1.0.0.
10. «queste non possono essere opzioni generali per il programma?» (le opzioni della linguetta Propagazione): spostate nel fascione, «La mia stazione» e «Previsione»; si costruiscono in `PropView`/`PropPage`.
11. «mi aspetto che la mappa tenga conto di quanto si arrivi negli usa. magari fai una media», «media pesata con gli spot pskreporter»: `Prop/SpotField.cs`.
12. (23/12/2026) «meno opzioni qua, più nella finestra di impostazioni», «poi la finestra di impostazioni con linguette»: fascione corto, `SettingsWindow` a linguette. «sì, aggiungi Esporta per YA-PROP a YA-NEC», col nome dell'antenna: `NecPattern`, `AntChoices` in `Prop/NecLobe.cs`; il formato del file è in `src/Engine/EsportaYaProp.cs` di YA-NEC.
13. (23/12/2026) «mi spieghi come secondo te io possa trasmettere in 14mhz e farmi ascoltare da sudamerica, se sono chiuso?»: l'orizzonte vale per ogni antenna (`HorizonAntenna`). «non si capisce niente delle iota»: nel groups.json min e max sono in valore assoluto; in risalto i gruppi di dxcc_matches_one_iota.json.
14. (23/12/2026, nella 1.2.1) «c'è ancora una zona di africa che non ascolto di frequente, vicino 3c0 e tu»: dietro un monte vicino (orizzonte da 3° in su) la lama di coltello era troppo ottimista; ora l'ombra si calcola sul profilo con l'equazione parabolica (`Prop/HillShadow.cs`), usata da `HorizonData.LossCurve` e `TerrainGain.Compute`. Controllata con un calcolo indipendente e con la lama di Fresnel. Lo stesso limite è nel «Terreno reale» di YA-NEC, e quindi nei CSV di una direzione che esporta.
15. (23/12/2026, nella 1.2.2) «mi spieghi io come ci arrivo a zd9? mi sembra che il terreno vicino non lo consideri affatto, a prescindere dal fatto che non consideri i lobi delle armoniche», poi «Correggi entrambe». Oltre i 7000 km il modello lungo di VOACAP sceglieva un angolo appena sopra la cresta: `VoacapEngine.HillCost` fa pagare a ogni angolo tutti i salti e la riflessione lungo tutto il percorso (`AntennaFarm.Hill`, da `PropForecast.Hill`); senza monti il modello resta quello di VOACAP. Nel riquadro della mappa, «Orizzonte 20°: toglie 30 dB in 15m» oppure «Terreno reale spento». In YA-NEC «Esporta per YA-PROP» calcola in una volta le bande scelte, con lo stesso azimut zero; l'antenna girevole usa `NecPattern.BestAz`.
16. (23/12/2026, nella 1.2.3) Nella finestra di avvio, «dove chiedere call e locatore, serve scrivere: Il calcolo è evidentemente probabilistico e non legato agli effetti del meteo locale che possono inficiare la realtà percepita all'antenna», e «la frase si deve vedere anche negli avvii successivi»: la finestra si apre a ogni avvio e la frase c'è sempre. Non aggiungere opzioni che la nascondano.

17. (24/12/2026, nella 1.2.5) IU5HIU Simona: «poco leggibile andandoci sopra con il mouse» (pulsanti della barra). Il tema Fluent al passaggio metteva il suo grigio con il testo nero: `Ui.Passaggio` fissa i colori di passaggio e pressione di pulsanti e tendine. La versione WinForms non ne aveva bisogno. «SI COMPILA E PUBBLICA».

18. (30/12/2026, nella 1.3.0) Suggerimenti di IK6BFH, mandati dall'autore: banda e modo dalla radio (`RadioLink.cs`: UDP, OmniRig, rigctld; sola lettura), linguetta «Attività CW», «Chi mi sente» («Elenco e mappa»: `HeardRenderer.cs`, sulla mappa spento di serie), SP e LP a confronto (`PropTable.Alt`, `Shown`, `LongWins`), antenna fissa o rotativa per banda (`prop_band_ant` = `modello:altezza:direzione`), ora locale accanto a UTC, un solo mondo (`Projection.Single`), spot usati per la correzione nei suggerimenti (`SpotText`). «Quando hai finito, compila e pubblica».

19. (30/12/2026, nella 1.3.1, «Pubblica la 1.3.1») «non puoi studiare come arrivare al sqlite?» (di Log4OM): `Log4Om.cs` legge `config.json` di Log4OM 2 (percorso del database, porta) e chiede la radio con `GetRadioStatus` sul controllo remoto UDP; il database, in sola lettura, lo leggeva già `StationLogs`. Provato con un Log4OM finto, mai con uno vero.

20. (31/12/2026, dopo la 1.3.1, non ancora pubblicata) Altri due suggerimenti di IK6BFH mandati dall'autore. «Inseguimento automatico della banda»: c'era già («Auto»), ma le decodifiche entravano nella mappa solo all'aggiornamento periodico; ora subito (`_decodeSoon`). «Click & Tune»: `AppState.TuneTo`, `RadioLink.Tune`, spento di serie (`click_tune`); «il cambio di frequenza dovrebbe essere inibito durante la trasmissione»: si manda la frequenza solo se la radio dice di essere in ricezione, un PTT sconosciuto vale come trasmissione. Con rigctld il PTT si chiede due volte a 650 ms, perché la memoria di Hamlib (500 ms) può dire «0» dopo un «non lo so». Provato con rigctld 4.5.5 vero e radio simulata, e con un Log4OM finto; mai con OmniRig, Log4OM o una radio veri, né la finestra di Windows 7.

**Tutte sono fatte nel codice delle due versioni (22/12/2026).** Come si leggono le mappe, soglie e limiti: `docs/PROPAGAZIONE.md`.

## Che cosa è stato fatto

- `10fee31` è la copia di YA-GT 1.4.0 (`ic8tem/ya-gt`, 3391417) con i soli nomi cambiati: `git diff 10fee31` mostra tutto quello che è cambiato dopo.
- Lettura data alla richiesta 1: via i fumetti "Chi mi sente" e "Chi sento io" da qualunque fonte. Gli spot restano come dato, non disegnato, per correggere la previsione. Senza fumetti da cliccare, la destinazione si sceglie cliccando un punto della mappa, una propria decodifica o una stazione del log, oppure scrivendo un locatore o un nominativo.
- Di serie sono accesi copertura VOACAP, KC2G, greyline, griglia e PSKReporter; spenti RBN, DM4X, DXMAPS e UDP, così il programma può stare aperto insieme a YA-GT (un cluster tiene un solo collegamento per nominativo; la porta UDP 2237 è una).
- Icona nuova (`tools/icona.py`). Setup con un `AppId` suo: quello copiato era di YA-GT e avrebbe fatto confondere i due programmi a Windows.

- Cluster: `ClusterCatalog.cs` (58 nodi, DXMAPS, due indirizzi propri, un nodo alla volta). Attività FT8: `Activity.cs`. DM4X spento di serie: un solo collegamento per nominativo, si scontrerebbe con YA-GT.
- Previsione: `Prop/Coverage.cs` (griglia di 4°, 24 ore in memoria), `Prop/Atlas.cs` (mappe per banda), `Prop/EsModel.cs` (foEs CCIR corretta con le ionosonde), `Giro.cs` (ionosonde GIRO, eSSN di riserva; se GIRO risponde 429, KC2G), `Prop/NecLobe.cs` (lobi CSV di YA-NEC), `Prop/TerrainView.cs`.
- Terreno (`Prop/Terrain.cs`, `AntModels.FreeField`): due correzioni rispetto a YA-NEC, da valutare anche là. Il profilo si semplifica entro λ/60, perché centinaia di tratti quasi allineati seghettavano il lobo; e la potenza delle orizzontali basse si conta con l'immagine. Sul mare piatto ora coincide con il calcolo sul suolo piatto.
- Etichette: `GeoLabels.cs`. DXCC da cty.dat senza i paesi solo WAE; call area in `Assets/callarea.csv` (fatti dal sito di EI8IC, testi e coordinate nostri: le sue mappe non si possono copiare qui); IOTA da `groups.json`, che scarica l'utente (uso personale non commerciale: non includerlo).
- Licenze da ricordare: dati GIRO CC BY-NC-SA 4.0; E-LAYER ANALYZER è PolyForm Noncommercial, stesso autore.

## Verificato e non verificato

- Verificato il 22/12/2026 su Linux, versione Avalonia, a schermo: mappe qualità, dove arrivo e MUF per zone, mappe per banda, attività FT8 (dati di esempio), tabella, terreno, finestre IOTA e lobi, azimutale, tema notte, fascione. Con dati veri: KC2G, NOAA, ionosonde tramite KC2G. Motore VOACAP 240 righe su 240.
- 1.1.0 pubblicata il 22/12/2026 (commit 3a4126d), 1.2.0 il 23/12/2026 («Pubblica YA-PROP 1.2.0»), 1.2.1 il 23/12/2026 («Pubblica YA-PROP 1.2.1»), 1.2.2 il 23/12/2026 («Pubblica entrambi», con YA-NEC 1.11.5), 1.2.3 il 23/12/2026 («abbiamo lo sloveno? penso di no, quindi aggiungi, compila e pubblica»).
- **1.0.0 pubblicata il 22/12/2026** («compila e pubblica») dal ramo `release`, commit 72044b3, tutti i sistemi. Le macchine Mac di GitHub a volte mancano: in quel caso si rilanciano i soli lavori falliti.
- La versione Windows 7 è stata avviata solo nella prova di GitHub (Windows Server, giro di 8 passi): a posto. Da guardare a mano: trascinamento del fascione, riquadro «La mia stazione» all'80-150 %, finestra di avvio al 150 %.
- PSKReporter arriva dal vivo (prova di GitHub). Non provati: collegamento ai cluster, `groups.json` vero (solo un campione scritto a mano), CSV vero di YA-NEC, grandezza 80% e 150 %.
- Call area: le mappe di EI8IC sono in gran parte del 2004 e i punti sono approssimati; Kazakistan, Finlandia e Cile seguono divisioni vecchie.

- 1.3.0 (30/12/2026): provati in Linux il confronto SP/LP, l'UDP con messaggi come quelli di NBMODES, rigctld con un server finto, il mondo unico. Mai provati: OmniRig vero, rigctld vero, spot in CW dal vivo dalla RBN.

## Limiti da tenere presenti

- Il segnale VOACAP non comprende l'Es: i 10-12 m possono risultare chiusi con un'apertura Es in corso. Idee in `hfcast-engine` (Apache-2.0).
- Con i vecchi CSV di una direzione il guadagno non cala fuori dall'azimut del file; con «Esporta per YA-PROP» sì.
- Fino alla 1.1.0 le 71 antenne di VOACAP non si caricavano (sigla del file cambiata per errore nel passaggio da YA-GT).

## Da fare: completare la 1.0.0

1. (fatto) Sottotitolo della finestra di avvio.
2. (fatto) Traduzioni delle frasi nuove, 36 lingue. Restano in italiano i nomi delle regioni nelle call area. `python3 tools/chiavi.py .` elenca le chiavi non più usate, alcune ereditate da YA-GT.
3. (fatto) `Credits.cs`.
4. (fatto) README, note di versione e fotografie (`docs/screenshots`).
5. (fatto) Testi dei pacchetti. La cask di Homebrew va aggiornata con versione e impronte dopo ogni release.
6. (fatto) Fotografie del workflow sul giro di 8 passi (`StartTour`). Da valutare il lavoro FreeBSD del ramo `freebsd-sperimentale` di YA-GT.
7. Aggiornamento automatico firmato: l'autore deve aggiungere da sé il segreto `UPDATE_SIGNING_KEY` in questo repository (la chiave pubblica nel codice è la stessa di YA-GT).
8. Prove: versione Windows 7, finestre e lingue non ancora guardate.

## Compilare e provare in locale

- Con NuGet raggiungibile: `dotnet build src/YaProp/YaProp.csproj -c Release` (SDK .NET 10).
- Senza NuGet (per esempio in una sessione cloud): `gh release download v1.3.1 -R ic8tem/ya-gt -p 'YA-GT-1.3.1-linux-x64.tar.gz'`, estrarlo e poi `dotnet build tools/prova-locale/prova-locale.csproj -c Release -p:R=/percorso/della/cartella/YA-GT`.
- Fotografie sotto Linux (Xvfb, xdotool, ImageMagick): `tools/prova-locale/clic.sh <cartella> YA-PROP <uscita> "16:clic 480 330" "24:foto mappa"`. Variabili: `YAPROP_SKIPSTART=1` salta la finestra di avvio, `YAPROP_DEMO=1` mette dati di esempio, `YAPROP_MAXIMIZED=1` finestra intera, `YAPROP_TOUR=<secondi>` giro automatico.
