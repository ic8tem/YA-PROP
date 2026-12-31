# Le mappe della propagazione

Guida a quello che YA-PROP mostra: che cosa vuol dire ogni mappa, con quali soglie, da dove vengono i numeri e dove non bisogna fidarsi. Il programma riguarda l'HF e si ferma ai 50 MHz.

## Prima di tutto: che cosa è una previsione

Il calcolo di base è VOACAP. VOACAP è una statistica: dice che cosa succede di solito in quel mese, a quell'ora UTC, con quel numero di macchie solari. **Non** dice che cosa succede oggi. YA-PROP lo avvicina alla giornata in due modi:

- usa un numero di macchie **effettivo**, ricavato dalle ionosonde (vedi «Il numero di macchie»);
- con «Correggi con gli spot» (nel fascione, sotto «Previsione», acceso di serie) confronta la previsione con gli spot dell'ultima ora che riguardano il tuo nominativo, e sposta l'SNR della banda di 10 dB al massimo. La correzione vale per adesso e si spegne nelle ore lontane: a due ore di distanza ne resta poco più di un terzo.

Tempeste geomagnetiche e brillamenti del momento non sono previsti. Non sono previsti nemmeno scatter, aurora, TEP e il miglioramento lungo la greyline.

## La mappa grande

Si accende con «Mappa della previsione», nei livelli a sinistra. Sotto c'è il menu della grandezza. La banda è quella scelta in alto: senza una banda si vedono i 20 m, con i 6 m si vede sempre la probabilità dell'Es, perché VOACAP non calcola i 50 MHz.

Il calcolo copre tutto il mondo con un punto ogni 4 gradi e sfuma fra un punto e l'altro: i confini dei colori sono indicativi. Entro 150 km dalla stazione non si calcola: lì il colore è la media dei punti accanto. Le mappe usano sempre la **via corta**; la via lunga si vede solo nella tabella della linguetta Propagazione.

Passando con il mouse sulla mappa si legge il valore nel punto.

### Qualità della propagazione, per banda

Che cosa passa sulla banda con una stazione di riferimento: **100 W e antenna isotropa (0 dBi) a tutti e due i capi**, con il rumore che hai scelto tu. Serve a giudicare la banda, non la tua stazione. Il colore viene dall'SNR mediano, cioè quello della giornata di mezzo del mese, in 2500 Hz come in WSJT-X:

| Giudizio | SNR mediano | Colore |
|---|---|---|
| scarsa: solo FT8 | da -21 dB | azzurro |
| discreta: anche CW | da -15 dB | giallo |
| buona: anche SSB | da +3 dB | verde chiaro |
| ottima: SSB forte | da +13 dB | verde scuro |

Sotto -21 dB la mappa resta vuota e la banda è data per chiusa.

La correzione con i **tuoi** spot qui non si applica, perché dipende dalla tua antenna. Si applica invece quella con gli spot dei dintorni, spiegata sotto.

### La correzione con gli spot dei dintorni

Con «Correggi con gli spot» e «Attività FT8 delle stazioni vicine» accesi, la mappa tiene conto di come si arriva **adesso**. Per ogni coppia FT8 fra una stazione vicina a te (entro il raggio scelto: 150, 300 o 500 km) e il resto del mondo, il programma confronta l'SNR misurato con quello previsto in quel punto per 100 W e un'antenna isotropa. La differenza corregge la mappa con una **media pesata**:

- conta di più lo spot recente: il peso si dimezza ogni 15 minuti, oltre l'ora non conta;
- conta di più lo spot nel tuo verso: con «Io trasmetto», quello in cui trasmette la stazione vicina;
- conta di più lo spot vicino al punto guardato: l'effetto cala con la distanza (scala di 900 km), quindi gli spot dagli Stati Uniti correggono gli Stati Uniti e non l'Australia;
- pochi spot correggono poco: con 2 coppie recenti si applica meno della metà della differenza, con 50 quasi tutta. Il massimo è 15 dB.

Se il modello dà la banda chiusa ma gli spot arrivano, la mappa si apre lì attorno: si parte da -30 dB e si aggiunge la correzione.

Dove non ci sono spot resta la previsione, corretta con i tuoi. Con le ore lontane da adesso l'effetto svanisce. Passando il mouse sulla mappa, nella riga in basso si legge «misurati … previsti …» per la banda scelta; lo stesso si vede nel riquadro della destinazione e nella tabella «Attività FT8». La correzione vale anche per la tabella verso una destinazione, per la via corta.

**Limiti.** Potenza e antenna delle altre stazioni non si conoscono: la media dice come arriva la stazione tipica dei dintorni. Chi non è decodificato non lascia spot, quindi dove il segnale è al limite la media è un po' ottimista.

### Dove arrivo io

Fin dove basta la **tua** stazione, con antenna, altezza, potenza e modo. Il colore dice in quanti giorni del mese, a quell'ora, il segnale raggiunge l'SNR richiesto dal modo:

| Giudizio | Giorni del mese | Colore |
|---|---|---|
| difficile | 10-30% | arancio |
| possibile | 30-70% | giallo |
| probabile | oltre 70% | verde |

Sotto il 10% la mappa resta vuota: non ci si arriva.

L'SNR richiesto, in 2500 Hz, è:

| Modo | SNR richiesto |
|---|---|
| FT8 | -21 dB |
| FT4 | -17 dB |
| CW | -15 dB |
| SSB | +3 dB |

Il valore si può cambiare in «La mia stazione», casella «SNR richiesto (dB)». Quando si cambia modo torna quello della tabella.

L'altra stazione si suppone con un'antenna isotropa e con un rumore uguale al tuo. Un corrispondente con una buona direttiva ti sentirà meglio di così, uno in città peggio.

Con «Io ricevo» nella linguetta Propagazione la mappa si rovescia: mostra **da dove ti arrivano** segnali da stazioni con la tua stessa potenza.

### SNR della banda

L'SNR mediano previsto per la tua stazione. Si colora solo dove l'affidabilità è almeno del 10% e l'SNR non sta più di 3 dB sotto quello richiesto. Il colore è tanto più pieno quanto più il collegamento è affidabile.

| SNR (dB in 2500 Hz) | Colore |
|---|---|
| da 0 in su | rosso |
| da -6 | arancio |
| da -12 | giallo |
| da -17 | verde |
| da -21 | verde acqua |
| sotto -21 | blu |

### Affidabilità della banda

Lo stesso numero di «Dove arrivo io», cioè i giorni del mese in cui si raggiunge l'SNR richiesto, a gradini più fitti: 10%, 30%, 50%, 70%, 90%, dal giallo al verde scuro.

### Banda migliore

In ogni punto la banda fra 160 e 10 m con l'affidabilità più alta per la tua stazione, se arriva almeno al 10%. Quando due bande stanno entro 2 punti percentuali, vince quella con l'SNR più alto. Colore più pieno = più affidabile.

### MUF che raggiungo, per zona

La MUF è la frequenza più alta che l'ionosfera riporta a terra su quel percorso. Qui è la **mediana del mese** dalla tua stazione a ogni punto: nella metà dei giorni sarà più bassa, nell'altra metà più alta. Dipende da dove sei, dal mese, dall'ora e dal numero di macchie. **Non** dipende dalla potenza né dall'antenna: una MUF alta non vuol dire che il segnale basti. Per quello c'è «Dove arrivo io».

I colori cambiano al limite basso di ogni banda: 1,8 - 3,5 - 5,3 - 7,0 - 10,1 - 14,0 - 18,07 - 21,0 - 24,89 - 28,0 - 50,0 MHz. Il colore dice quindi qual è la banda più alta che sta sotto la MUF.

Sulla mappa ci sono anche le etichette di 12 zone: Europa, Nord Africa e Medio Oriente, Africa, Asia centrale e Siberia, Asia del sud, Estremo Oriente, Sud-est asiatico, Oceania, Nord America est, Nord America ovest, Centro America e Caraibi, Sud America. Ogni zona è letta in pochi punti campione, tre o quattro. L'etichetta porta la MUF del punto migliore e la banda più alta che ci sta sotto. Il suggerimento aggiunge la MUF del punto peggiore e la **FOT**.

La FOT, frequenza ottima di lavoro, è l'**85% della MUF** dell'etichetta. Lavorare vicino alla MUF rende bene ma basta poco per restare fuori: la FOT lascia un margine per i giorni meno buoni. Per esempio, con la MUF a 25 MHz la FOT è 21,2 MHz: i 12 m sono al limite, i 15 m sono la scelta prudente.

### foEs, MUF dello strato Es, Es a 50 MHz

Sono le tre mappe dello strato E sporadico, spiegate più avanti.

| Mappa | Gradini |
|---|---|
| foEs (MHz) | sotto 2, poi 2 - 3 - 4 - 5 - 7 - 9 |
| MUF dello strato Es (MHz) | gli stessi limiti di banda della MUF |
| Es a 50 MHz: probabilità | 1% - 3% - 10% - 25% - 50% |

La foEs è quella **del luogo**. Le altre due sono **del percorso** dalla tua stazione a quel punto.

### Ora e animazione

Il cursore sceglie l'ora UTC. «Anima 24 ore» le fa scorrere una dopo l'altra, aspettando quelle non ancora calcolate. «Adesso» torna all'ora attuale. Con un'altra ora la greyline si sposta con la mappa, mentre i dati in diretta (KC2G, ionosonde, aurora) si nascondono, perché valgono solo per adesso.

## Confini, paesi, call area e IOTA

Il fascione a sinistra si allarga e si stringe trascinando il bordo; con un doppio clic sul bordo torna alla larghezza di serie. Nel fascione c'è solo quello che si cambia guardando la mappa; il resto è in Impostazioni, divisa in linguette (Stazione, Previsione, Mappa, Spot e cluster, Decodifiche e log, UDP, Programma). Le opzioni della mappa:

- **Proiezione**: Mercatore o Azimutale, centrata sulla tua stazione.
- **Confini geografici**: sempre visibili, sopra i colori della previsione.
- **Quadrati WWL**: a scelta, spenti di serie.
- **Paesi DXCC**: il prefisso di ogni paese, da cty.dat; ingrandendo compare anche il nome. Dove non c'è posto si mostrano prima i paesi con più prefissi. I paesi validi solo per il WAE non ci sono.
- **Call area**: compaiono ingrandendo. Quale area copre quale regione viene dal sito di EI8IC, in gran parte da mappe del 2004: dove le regioni sono cambiate dopo, i nomi sono indicativi. Il punto dell'etichetta è rappresentativo, non è il centro esatto. La cifra del nominativo non sempre dice da dove si trasmette: negli Stati Uniti si può tenere quella vecchia dopo un trasloco.
- **Isole IOTA**: serve l'elenco ufficiale dei gruppi (groups.json), che è per uso personale non commerciale e per questo non è nel programma: con «Elenco IOTA…» si apre la pagina da cui scaricarlo e si sceglie il file. Si può aggiungere dxcc_matches_one_iota.json: i gruppi che comprendono un intero paese DXCC compaiono **in risalto**, perché lì il riferimento è certo. Ingrandendo si vedono prima i riferimenti, poi i nomi, infine i riquadri ufficiali. Nella riga in basso, con «IOTA?», i gruppi che possono comprendere il punto sotto il mouse: il riquadro contiene anche mare e terraferma, quindi va verificato sull'elenco delle isole valide.

## Mappe per banda

La linguetta mette insieme una mappa piccola per ogni banda, dai 160 ai 10 m, più i 6 m con la probabilità dell'Es. L'ora è quella della mappa grande. In alto si sceglie fra «Qualità della propagazione» e «Dove arrivo io», con le soglie viste sopra.

Accanto al nome della banda ci sono le zone del mondo aperte, dalla migliore. In «Dove arrivo io» una zona entra nell'elenco solo da «possibile» in su. Un clic apre la mappa grande di quella banda.

## La mia stazione

«La mia stazione», nel fascione a sinistra, contiene tutte le opzioni che valgono per l'intero programma: mappe, tabella e attività. Dopo aver scritto un numero si preme Invio o si esce dalla casella.

1. **Antenna**: isotropa, antenne pronte (dipolo, V invertita, verticali, Yagi, Moxon, quad, delta loop), file VOACAP, antenne di VOACAP, lobi di YA-NEC.
2. **Altezza** in metri sul suolo: del centro per dipoli, Yagi e loop, del vertice per la V invertita, della base per le verticali (0 = a terra con i radiali).
3. **Modo**: decide l'SNR richiesto.
4. **Potenza** in watt, quella che arriva all'antenna.

Ci sono anche il rumore del posto (industriale, residenziale, rurale, isolato), il suolo, la rotativa o la direzione fissa, il terreno reale con il locatore preciso e un'antenna diversa per ogni banda. Sotto «Previsione» stanno il numero di macchie e la correzione con gli spot. Nella linguetta Propagazione restano la destinazione, la via corta o lunga e il verso.

Tre avvertenze:

- «Rotativa» vuol dire che l'antenna è sempre puntata verso il punto calcolato: sulla mappa è come girarla in tutte le direzioni. Per un'antenna fissa va spenta e va scritta la direzione.
- Se hai impostato «Per banda…», per quelle bande vale l'antenna della banda: l'antenna generale non la cambia.
- Le antenne pronte sono modelli semplificati. Se hai il modello della tua antenna in YA-NEC, conviene importare il lobo.

## Da dove viene la MUF

Nel programma ci sono tre MUF diverse. Confonderle porta fuori strada.

| Dove si legge | Che cos'è | Quanto è fresca |
|---|---|---|
| Mappa «MUF che raggiungo» e tabella | Calcolata da VOACAP con le mappe mensili CCIR, **per il percorso** da te a quel punto | Statistica del mese, avvicinata alla giornata dal numero di macchie effettivo |
| Livello «Propagazione KC2G» | MUF(3000) di prop.kc2g.com, ricavata dalle ionosonde: vale per un salto di 3000 km con il punto di mezzo in quel **luogo** | Situazione attuale |
| Triangoli «Ionosonde GIRO» | MUF(3000) misurata da ogni ionosonda sopra di sé, nel suggerimento | Ultimo ionogramma |

Il livello KC2G e la MUF(3000) di GIRO si guardano accanto alla previsione: non entrano direttamente nel calcolo di VOACAP. Nel calcolo entra solo il numero di macchie effettivo.

Quasi sempre decide lo strato F. Il motore però prende la più alta fra E, F1 e F2: sui percorsi brevi di giorno può essere quella di uno strato più basso. L'E sporadico non c'è.

### Il numero di macchie

Con «Automatico» si usa, in ordine:

1. l'**eSSN di KC2G**, il numero di macchie effettivo ricavato dalle ionosonde;
2. se KC2G non si legge, l'**eSSN calcolato qui dalle ionosonde GIRO**: quello che porta la foF2 delle mappe CCIR sui valori misurati nelle ultime 24 ore. Servono almeno 12 confronti;
3. altrimenti il numero previsto per il mese dal NOAA.

Con «Manuale» vale il numero scritto a mano, che si usa anche quando la rete manca. È un solo numero per tutto il mondo: corregge la media, non una zona disturbata.

## Le ionosonde GIRO

Sono 62 stazioni della rete GIRO, lette ogni 15 minuti dal Lowell GIRO Data Center (lgdc.uml.edu). Se il servizio non risponde o chiede di rallentare, gli ultimi valori delle stesse ionosonde si prendono da prop.kc2g.com, che li ripubblica in una richiesta sola: ci sono meno stazioni e manca la storia delle 24 ore. Il triangolo ha il colore della foEs. È grigio se la traccia Es non c'era o se il dato ha più di 90 minuti. Oltre le 6 ore la stazione non si disegna. Il suggerimento confronta foEs e foF2 misurate con la mediana del mese: è il modo più rapido per capire se oggi l'ionosfera sta sopra o sotto la norma.

I valori vengono dalla lettura automatica degli ionogrammi e possono essere sbagliati.

I dati GIRO hanno licenza CC BY-NC-SA 4.0: **solo uso non commerciale**, con citazione. La citazione è: Reinisch B.W., Galkin I.A., «Global Ionospheric Radio Observatory (GIRO)», *Earth Planets Space* 63, 377-381, 2011.

## Lo strato Es

L'E sporadico è calcolato a parte, perché VOACAP qui non lo mette nel segnale.

1. Si parte dalle mappe mensili della foEs che usa VOACAP: mediana e valori alti e bassi del mese.
2. Le ionosonde GIRO con un dato fresco spostano la foEs verso il valore misurato. L'effetto cala con la distanza (scala di 700 km, niente oltre 2100 km), con l'età del dato e con le ore di distanza da adesso: si dimezza circa ogni ora e mezza. Dove non ci sono ionosonde vicine resta la statistica del mese. La legenda dice quante ne sono state usate.
3. Il percorso è diviso in salti fino a 2200 km, con lo strato a 110 km, per **tre salti al massimo**. La MUF Es è la foEs moltiplicata per un fattore che dipende dalla lunghezza del salto, circa 5 a 2000 km. Decide il punto più debole del percorso.
4. La probabilità a 50 MHz è la probabilità che lo strato regga 50,313 MHz su tutti i salti.

La tabella della linguetta Propagazione porta gli stessi numeri ora per ora, anche per i 10 m.

**Limiti**

- È una statistica mensile. Le singole aperture forti sui 50 MHz, quelle che contano, sono **sottostimate**: una probabilità bassa non esclude un'apertura in corso. Meglio guardare anche i triangoli GIRO e l'attività FT8 sui 6 m.
- La probabilità dice se lo strato regge la frequenza, **non** quanto è forte il segnale. Potenza, antenna e modo non contano.
- Il calcolo del segnale **non comprende l'Es**: qualità, «Dove arrivo io», SNR, affidabilità e banda migliore possono dare chiusi i 10 o i 12 m anche con una buona apertura Es.
- L'Es è a macchie. Una ionosonda vede quello che ha sopra, non quello che c'è a 500 km.
- Il prodotto dei salti li tratta come indipendenti: su due o tre salti è un'approssimazione.

## Via corta e via lunga a confronto

Nella linguetta Propagazione, la voce «SP e LP a confronto» calcola tutte e due le vie. Ogni casella mostra la più favorevole; il triangolino arancio in alto a sinistra segna quelle in cui conviene la via lunga, e nella colonna «Migliore» accanto alla banda c'è SP o LP. Il suggerimento riporta le due vie con azimut, affidabilità, SNR ed elevazione. La correzione con i tuoi spot vale per tutte e due le vie, quella con gli spot dei dintorni solo per la via corta.

Il suggerimento delle caselle corrette (punto blu o rosso) elenca gli spot usati: nominativo, SNR ricevuto e previsto, modo, fonte, distanza ed età.

## Banda e modo dalla radio

Con la voce «Auto» della tendina Banda, YA-PROP segue la radio. Da dove legge si sceglie in Impostazioni › Radio:

- **NBMODES, WSJT-X, JTDX, MSHV**: i messaggi UDP del programma digitale. Se l'ascolto UDP è spento si accende da solo. La porta la può tenere un programma solo: con YA-GT aperto si usa il suo inoltro.
- **Log4OM 2**: YA-PROP gli chiede ogni secondo e mezzo frequenza e modo della radio, con qualunque sistema la comandi. Serve il controllo remoto (UDP, di serie porta 2241) acceso nelle impostazioni di Log4OM; la porta si legge da lì da sola. Il database SQLite di Log4OM contiene solo i QSO già registrati, quindi la banda di adesso non ci si trova: serve ai quadrati e al log sulla mappa, e «Trova i log sul computer» lo trova dovunque Log4OM lo tenga.
- **OmniRig**: solo in Windows, Rig 1 o Rig 2.
- **rigctld** di Hamlib: indirizzo e porta (di serie 127.0.0.1:4532).

Le decodifiche nuove compaiono sulla mappa appena arrivano: dopo un cambio di banda non si aspetta il prossimo aggiornamento.

Volendo, la stazione scelta nel programma digitale («DX Call») diventa la destinazione della previsione.

### Clic su una stazione: la radio si sintonizza

Di serie YA-PROP legge soltanto. In Impostazioni › Radio si può accendere «Clic su una stazione della mappa: sintonizza la radio», con Log4OM, OmniRig o rigctld (il protocollo UDP di WSJT-X non permette di cambiare la frequenza).

- **Le tue decodifiche**: la radio torna sulla frequenza su cui era quando le hai ricevute.
- **Chi mi ha sentito, sulla mappa**: la frequenza dello spot in CW e in fonia; in FT8 e FT4 la frequenza di chiamata, senza il tono audio. È dove ti hanno ricevuto, non per forza dove quella stazione trasmette.
- Se cambia la banda, la tendina passa ad «Auto» e la mappa mostra quella nuova. Con «Tutte» si rivedono tutte.
- Si manda solo la frequenza: il modo di emissione resta quello della radio.
- **Mai in trasmissione.** Prima di ogni comando si chiede alla radio se trasmette; se non lo sa dire, la frequenza non cambia e la barra in basso lo spiega. Con rigctld può servire l'opzione del PTT (per esempio `-P RIG`). Un comando non eseguito subito si butta, non parte più tardi.

## Antenna e terreno vero

In «Per banda…» ogni banda può avere il suo modello, la sua altezza e la sua direzione: come la mia antenna, rotativa, oppure fissa a un certo numero di gradi.

### Terreno reale

Con «Terreno reale (HFTA, Copernicus GLO-30)» in «La mia stazione», il diagramma verticale dell'antenna si calcola sul profilo vero del terreno, con il metodo di YA-NEC, alla HFTA: riflessioni, diffrazione e mare. Il profilo è lungo 5 km, con un punto ogni 20 m; le direzioni vanno a passi di 10 gradi sulla mappa e di 2 nella tabella. Vale per le antenne pronte, orizzontali e verticali, e per i lobi di YA-NEC. Non vale per i file VOACAP e per le antenne di VOACAP.

- Le quote Copernicus si scaricano la prima volta e restano nella cartella dei dati.
- Conviene scrivere il **locatore preciso dell'antenna**, a 8 o 10 caratteri: con 6 caratteri il punto può cadere a chilometri di distanza.
- La **quota del sito** si può scrivere a mano, in «Terreno e lobi…», quando Copernicus sbaglia: antenna su un tetto o sul ciglio di una scogliera. Vuota = quella di Copernicus.

Copernicus GLO-30 ha una maglia di circa 30 m e descrive la superficie, compresi in parte edifici e alberi: un gradino stretto o una falesia possono uscire smussati. Il calcolo segue un profilo per volta e non vede gli ostacoli di lato.

«Terreno e lobi…» mostra il profilo e il lobo sul terreno vero contro quello sul suolo piatto. Se c'è una destinazione e l'azimut è puntato verso di lei, mostra anche gli angoli d'arrivo previsti da VOACAP nelle 24 ore, e quanti dB si guadagnano o si perdono proprio a quegli angoli.

### Orizzonte a 360°

Con «Orizzonte…» in «La mia stazione» (o la casella «Orizzonte a 360°» in «Terreno e lobi…») si vede quanto cielo copre il terreno in ogni direzione, un grado alla volta, fino a **100 km**. Entro i 5 km le quote sono quelle di Copernicus GLO-30, più lontano quelle di GLO-90 (maglia di 90 m). Si tiene conto della curvatura terrestre, con il raggio di 4/3 usato per le onde radio.

La tabella dice, per ogni zona del mondo e per la banda scelta: l'azimut per la via corta, l'angolo dell'orizzonte e la distanza dell'ostacolo, gli angoli d'arrivo che VOACAP prevede nelle 24 ore e quanti dB toglie l'orizzonte a quegli angoli. Per un monte entro i 5 km che sporge almeno 3° si segue l'onda lungo il profilo vero (equazione parabolica): l'antenna bassa davanti a un pendio e una cima larga tolgono molto più di una cresta sottile. Il calcolo resta nel piano verticale verso la stazione: non conta i giri attorno al monte. Per gli ostacoli bassi o lontani vale la lama di coltello: un segnale che sfiora la cresta perde 6 dB, sotto la cresta di più. La perdita riguarda solo l'ostacolo; il guadagno o la perdita del lobo sul terreno si vedono in «Terreno e lobi…».

Con il terreno reale acceso, anche i monti oltre i 5 km entrano nella previsione, quando sporgono sopra l'orizzonte vicino. La prima volta si scaricano di solito 10-40 MB; se manca la rete, la previsione si ferma ai 5 km.

**Oltre i 7000 km.** Lì VOACAP usa un metodo approssimato, che sceglie l'angolo di partenza migliore senza far tornare il numero dei salti. Dietro un monte prendeva un angolo appena sopra la cresta e dava aperta una zona lontana con quella più vicina, nella stessa direzione, chiusa. Ora ogni angolo paga l'assorbimento e le riflessioni sul suolo di tutti i salti che gli servono, e deve essere riflesso lungo tutto il percorso. Dove l'orizzonte è libero il risultato resta quello di VOACAP.

Il riquadro in alto a destra della mappa dice sempre se il terreno è nel conto: «Orizzonte 20°: toglie 30 dB in 15m» verso la destinazione, per l'ora attuale, oppure «Terreno reale spento».

**Limiti.** Serve il locatore preciso. Case, muri e alberi vicini possono non esserci o risultare spostati. Ogni zona è rappresentata da un punto solo. Con ostacoli in fila si conta quello più alto entro i 5 km e quello più alto oltre.

### Orizzonte e antenne senza lobo

Con «Terreno reale» acceso l'orizzonte vale per **tutte** le antenne. Le antenne pronte e quelle di YA-NEC hanno il calcolo completo del lobo sul terreno; all'isotropa, ai file e alle antenne di VOACAP e alle bande per cui manca il lobo si toglie la perdita dell'ostacolo, come nella tabella dell'orizzonte. La mappa «Qualità della propagazione» resta senza terreno, perché non dipende dalla mia stazione.

### Antenne di YA-NEC

Per usare il diagramma vero della tua antenna:

1. in YA-NEC aprire il modello, calcolarlo sulla banda che interessa e premere **«Esporta per YA-PROP»**, nella fascia dei Diagrammi (YA-NEC 1.11.4 o successiva); scrivere il nome dell'antenna;
2. in YA-PROP: Impostazioni, Stazione, «Lobi di YA-NEC…», «Importa CSV…»;
3. nel fascione scegliere l'antenna **con il suo nome**.

Serve un file per ogni banda: da YA-NEC 1.11.5 si scelgono le bande nella finestra di esportazione e i file si fanno tutti insieme, armoniche comprese. I file con lo stesso nome fanno un'antenna sola. Nella finestra dei lobi il nome si può cambiare.

Il file contiene il campo dell'antenna in tutte le direzioni, sopra e sotto l'orizzonte, con le due polarizzazioni e la fase. YA-PROP aggiunge il suolo o il terreno vero. Sul suolo piatto il guadagno coincide con quello del NEC entro 0,01 dB nelle prove fatte (Yagi, verticale con radiali, sloper). Se «Rotativa» è spenta, di lato e dietro vale il guadagno vero dell'antenna; la direzione da scrivere è quella del massimo sulla banda da cui si è esportato, e sulle armoniche i lobi stanno dove li mette il NEC. Se è accesa, su ogni banda si punta il lobo migliore. L'antenna si suppone accordata: con un ROS alto le perdite di cavo e accordatore non sono contate. L'altezza è quella del modello; se il modello è in spazio libero vale quella scritta nel fascione.

Si possono importare anche i file di «Esporta CSV» del Terreno reale, che portano una direzione sola e non dicono la polarizzazione. Entro 5 gradi dall'azimut del file vale la curva sul terreno reale così com'è; agli altri azimut si usa sempre lo stesso lobo, quindi il guadagno non cala di lato né dietro. Conviene il file nuovo.

Se sulla banda scelta manca il lobo, il fascione lo dice («isotropa: manca il lobo dei 20m») e lì si calcola con un'antenna isotropa.

## Attività FT8

La linguetta mostra che cosa si sente davvero in FT8 intorno a te, anche se non sei in aria. Conta le coppie di stazioni in cui **un solo capo** è entro il raggio scelto (150, 300 o 500 km; di serie 300) e le mette nella casella della banda e della zona dell'altro capo. Se tutti e due i capi sono vicini la coppia non conta. Sulla mappa non si disegna niente.

- **Numero**: coppie diverse negli ultimi 15 minuti.
- **Freccia**: confronto con i 15 minuti prima. ↑ in crescita, → stabile, ↓ in calo. È attendibile dopo mezz'ora di raccolta.
- **Barrette**: l'ultima ora, a scaglioni di 5 minuti.
- **Colore di fondo**: affidabilità prevista per la tua stazione in FT8 (-21 dB) verso il punto migliore della zona, all'ora attuale. Per i 6 m è la probabilità dell'Es.
- **Bordo arancio**: almeno 2 coppie negli ultimi 15 minuti su una banda che il modello dava sotto il 10%. Sono le caselle più interessanti: oggi va meglio della statistica, oppure c'è un modo di propagazione che VOACAP non considera.

Le fonti sono PSKReporter (acceso di serie), Reverse Beacon Network, DM4X e un cluster a scelta: vedi [CLUSTER.md](CLUSTER.md). Un raggio più grande usa più traffico di rete.

**Limiti.** Una casella vuota non vuol dire banda chiusa: può non esserci nessuno in onda o in ascolto. I numeri dipendono da quante stazioni ci sono vicino a te e nella zona, quindi non si confrontano fra zone diverse: conta la tendenza nella stessa casella. Le stazioni vicine possono avere antenne e potenze molto diverse dalle tue. Gli spot senza locatore si contano solo se la stazione vicina ha una posizione nota (CALL3.TXT); per quella lontana può bastare il paese.

## Attività CW

La stessa tabella, ma con gli spot in CW. La fonte è la Reverse Beacon Network, o un cluster con la rete skimmer: di serie la RBN è spenta, e nella linguetta c'è la riga da cliccare per accenderla. Il colore di fondo è l'affidabilità prevista per la tua stazione in CW (-15 dB in 2500 Hz). Gli skimmer sono molti meno delle stazioni che mandano i rapporti FT8 a PSKReporter: se la tabella resta vuota conviene allargare il raggio.

## Chi mi sente

L'elenco delle stazioni che hanno ricevuto il tuo nominativo nell'ultima ora: ora UTC, banda, modo, frequenza, SNR, chilometri, azimut, locatore e fonte. Segue la tendina Banda. Un clic su un'intestazione ordina, un clic su una stazione la sceglie come destinazione della previsione.

La colonna «Previsto» è l'SNR che VOACAP dà sullo stesso percorso, con la tua antenna e la tua potenza. «< -40» vuol dire che per il modello la banda era chiusa. In CW il confronto non vale: la RBN misura l'SNR sul rumore del proprio ricevitore, non in 2500 Hz.

Le stesse stazioni si possono vedere sulla mappa, un punto per ciascuna col colore dell'SNR: Impostazioni › Mappa › «Chi mi ha sentito, sulla mappa». Di serie è spento.

## Come leggerle insieme

1. «Mappe per banda», qualità: quali bande sono aperte e verso dove.
2. «Dove arrivo io», con il proprio modo: se la mia stazione basta.
3. «MUF che raggiungo»: se la banda è al limite o c'è margine.
4. «Attività FT8» e triangoli GIRO: se oggi va come la statistica, meglio o peggio.

Quando la previsione e quello che si sente non vanno d'accordo, ha ragione quello che si sente.
