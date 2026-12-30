namespace YaProp.Core;

/// <summary>Riconoscimenti mostrati nella finestra About (uguali nelle due versioni) e nel README.</summary>
public static class Credits
{
    public static readonly (string text, string url)[] List =
    {
        ("PSKReporter — Philip Gladstone N1DQ: flusso MQTT (mqtt.pskreporter.info) e interfaccia HTTP", "https://pskreporter.info"),
        ("Reverse Beacon Network (telnet.reversebeacon.net)", "https://www.reversebeacon.net"),
        ("Cluster DM4X (dm4x.ddns.net:8500): spot PSKReporter in forma di cluster", ""),
        ("DXMAPS — Gabriel Sampol EA6VQ: cluster con rete skimmer (dxmaps.com:7300), uno di quelli a scelta", "https://www.dxmaps.com"),
        ("Elenco dei 58 cluster DX a scelta, da YA-CONTEST (IC8TEM): ricavato da dxcluster.info, Reverse Beacon Network, DXLab Wiki e NG3K", "https://www.dxcluster.info"),
        ("prop.kc2g.com — Andrew Rodland KC2G: mappe di propagazione MUF/foF2 (GeoJSON)", "https://prop.kc2g.com"),
        ("Dati delle ionosonde: Global Ionospheric Radio Observatory (GIRO), Lowell GIRO Data Center, licenza CC BY-NC-SA 4.0 (solo uso non commerciale). Reinisch B.W., Galkin I.A., \"Global Ionospheric Radio Observatory (GIRO)\", Earth Planets Space 63, 377-381, 2011", "https://lgdc.uml.edu"),
        ("hfcast-engine — jonathanmcsweet (Apache-2.0): solo l'idea del numero di macchie effettivo del giorno ricavato dalle ionosonde, nessun codice copiato", "https://github.com/jonathanmcsweet/hfcast-engine"),
        ("NOAA Space Weather Prediction Center: modello OVATION Prime dell'ovale aurorale", "https://www.swpc.noaa.gov"),
        ("DVOACAP — Alex Shovkoplyas VE3NEA (MIT): motore VOACAP portato in C# per la linguetta Propagazione", "https://github.com/VE3NEA/DVOACAP"),
        ("VOACAP (NTIA/ITS, Voice of America; pubblico dominio) e voacapl di Jim Watson M0DNS: formato dei file d'antenna", "https://github.com/jawatson/voacapl"),
        ("Terreno reale: calcolo alla HFTA (R. D. Straw N6BV, ARRL Antenna Book) ripreso da YA-NEC (IC8TEM)", "https://github.com/ic8tem/YA-NEC"),
        ("Copernicus DEM GLO-30: © DLR e.V. 2010-2014 e © Airbus Defence and Space GmbH 2014-2018, forniti nell'ambito di COPERNICUS dall'Unione Europea e dall'ESA (AWS Open Data)", "https://registry.opendata.aws/copernicus-dem/"),
        ("Indici solari: eSSN di prop.kc2g.com o, se manca, ricavato dalle ionosonde GIRO; SSN previsto e Kp planetario del NOAA SWPC", "https://prop.kc2g.com"),
        ("ARRL Logbook of The World (LoTW): report ADIF delle conferme", "https://lotw.arrl.org"),
        ("QLog — Ladislav Foldyna OK1MLG: struttura del database qlog.db", "https://github.com/foldynl/QLog"),
        ("Log4OM 2 — Daniele Pistollato IW3HMH: log SQLite (tabella log, conferme qsoconfirmations) e controllo remoto UDP", "https://www.log4om.com"),
        ("N1MM Logger+, KLog (EA4K), MacLoggerDX, DXLab DXKeeper (AA6YQ), N3FJP ACLog, Swisslog, HRD Logbook, CQRLOG (OK2CQR): formati dei log", "https://n1mmwp.hamdocs.com"),
        ("Wavelog e Cloudlog (API get_contacts_adif); QRZ.com Logbook API", "https://github.com/wavelog/Wavelog/wiki/API"),
        ("MySqlConnector (MIT)", "https://mysqlconnector.net"),
        ("Verifica UDP: impostazioni ricavate dai sorgenti di WSJT-X, JTDX, MSHV (LZ2HV), MadModem (IZ6NNH), Aurora (IU3WJQ) e QLog", "https://github.com/wifi75/Aurora"),
        ("Protocollo UDP di WSJT-X (K1JT e WSJT Development Group); JTDX; MSHV (LZ2HV)", "https://wsjt.sourceforge.io"),
        ("CALL3.TXT: WSJT-X Improved (DG2YCB), CALL3 EME di W7GJ, grid_data.bin di JTDX, database di MSHV-IC8TEM e LIVETROPOVHF", ""),
        ("G7VRD: ricerca dei locatori per nominativo (api.g7vrd.co.uk)", "https://api.g7vrd.co.uk"),
        ("cty.dat — Jim Reisert AD1C (country-files.com): prefissi e paesi DXCC", "https://www.country-files.com"),
        ("Call area dei paesi: quale area copre quale regione viene dal sito di Tim Makins EI8IC; testi e coordinate sono di YA-PROP", "https://www.mapability.com/ei8ic/"),
        ("Gruppi IOTA: elenco di Islands On The Air (IOTA) Ltd, scaricato dall'utente per uso personale; non è incluso nel programma", "https://www.iota-world.org"),
        ("Natural Earth: coste e confini (pubblico dominio)", "https://www.naturalearthdata.com"),
        ("Carattere Inter — Rasmus Andersson e Inter Project Authors (SIL Open Font License 1.1, licenza in licenses/Inter-OFL.txt)", "https://rsms.me/inter/"),
        ("Avalonia UI, MQTTnet, Microsoft.Data.Sqlite / SQLite", "https://avaloniaui.net"),
        ("Codice ripreso da YA-GT, YA-NEC (terreno reale), E-LAYER ANALYZER (ionosonde GIRO), LIVETROPOVHF e LoTW Grid Map v2, tutti di IC8TEM", "https://github.com/ic8tem"),
        ("Idee della base comune dei programmi IC8TEM (impostazioni che non perdono chiavi, controllo degli aggiornamenti, errori di rete nella barra, riconnessione, schermi piccoli) da JTDX-VU e MSHV per macOS di Manoj Kumar R VU2CPL (GPLv3): sono idee, il codice è scritto da capo", "https://github.com/vu2cpl"),
    };
}
