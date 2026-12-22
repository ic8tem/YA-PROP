using YaProp.Core.Prop;
using System.Globalization;

namespace YaProp.Core;

/// <summary>Una stazione del log (QLog o Log4OM) da mostrare sulla mappa.</summary>
public sealed class QLogPoint
{
    public string Call = "";
    public LatLon Pos;
    public bool Approx;
    public bool Lotw, Qsl;
    public int Qsos;
    public string Bands = "";
}

/// <summary>Fotografia dei dati per il disegno: si rifà a ogni aggiornamento (1-30 minuti) o su richiesta.</summary>
public sealed class Frame
{
    public DateTime Utc = DateTime.UtcNow;
    /// <summary>Spot dell'ultima ora usati per correggere la previsione: se ne tiene solo il numero, sulla mappa non si disegnano.</summary>
    public int CheckSpots;
    public List<Decode> Decodes = new List<Decode>();
    public Dictionary<string, SquareInfo> Squares = new Dictionary<string, SquareInfo>();
    public bool SquaresGrey;
    public string SquaresTitle = "";
    public List<QLogPoint> QLog = new List<QLogPoint>();
    public FrameStats Stats = new FrameStats();
}

/// <summary>Statistiche del riquadro in alto a destra.</summary>
public sealed class DirStats
{
    public int Stations, Squares, Countries;
    public double MaxKm; public string MaxCall = "";
    public int? BestSnr; public string BestCall = "";
}

public sealed class FrameStats
{
    public string Band = "";
    public DirStats Decodes = new DirStats();
    public int SqWorked, SqConfirmed, SqLotw, SqAllHf;
    public bool HasSquares;
}

/// <summary>Stato del programma: impostazioni, fonti, archivi, livelli della mappa e aggiornamento periodico.</summary>
public sealed class AppState
{
    public readonly Settings S = new Settings();
    public readonly CallDb CallDb = new CallDb();
    public readonly Cty Cty = new Cty();
    public readonly SpotStore Spots = new SpotStore();
    public readonly DecodeStore Decodes = new DecodeStore();
    public readonly PskMqtt Mqtt = new PskMqtt();
    public readonly WsjtxUdp Udp = new WsjtxUdp();
    public readonly Kc2gData Kc2g = new Kc2gData();
    public readonly AuroraData Aurora = new AuroraData();
    public readonly LotwLog Lotw = new LotwLog();
    public readonly QLogDb QLog = new QLogDb();
    /// <summary>Altri log di stazione (file ADIF/Cabrillo/SQLite/Access, MySQL, Wavelog, QRZ), uno per riga.</summary>
    public readonly StationLogs Logs = new StationLogs();
    /// <summary>Quando la nuvoletta di una mia decodifica è comparsa in un quadrato nuovo (nominativo|quadrato): lampeggia almeno 2 minuti.</summary>
    public readonly Dictionary<string, DateTime> NewSquareSeen = new Dictionary<string, DateTime>();

    // --- destinazione della previsione. In YA-GT era il fumetto cliccato; qui i fumetti degli spot non ci sono, quindi vale
    //     qualunque punto della mappa, una mia decodifica, una stazione del log, oppure un locatore o un nominativo scritto.
    /// <summary>Clic sulla mappa: sceglie la destinazione e ne disegna la traiettoria breve (SP) e quella lunga (LP).</summary>
    public bool ClickPaths = true;
    /// <summary>Nome della destinazione: il nominativo, oppure il locatore a 6 caratteri del punto.</summary>
    public string DestName = "";
    public LatLon? DestPos;
    /// <summary>Nominativo di cui si conosce solo il paese (cty.dat): la posizione è indicativa.</summary>
    public bool DestApprox;
    /// <summary>La destinazione è cambiata (dalla mappa o dalla casella "Verso").</summary>
    public event Action DestChanged;
    (string name, LatLon? pos, bool approx) _prevDest;

    public void SetDest(string name, LatLon? pos, bool approx = false)
    {
        _prevDest = (DestName, DestPos, DestApprox);
        DestName = pos.HasValue ? name ?? "" : ""; DestPos = pos; DestApprox = pos.HasValue && approx;
        SaveSettings();
        DestChanged?.Invoke();
        RequestProp(true);
        Updated?.Invoke();
    }

    /// <summary>Il primo clic di un doppio clic ha già cambiato la destinazione: si rimette quella di prima.</summary>
    public void UndoDest() { var p = _prevDest; SetDest(p.name, p.pos, p.approx); }

    /// <summary>
    /// Destinazione scritta a mano: un locatore (da 4 a 10 caratteri) o un nominativo, con la posizione di CALL3.TXT o, se non c'è,
    /// quella del paese (cty.dat). Vuoto = nessuna destinazione. Restituisce falso, con il messaggio, se non si trova.
    /// </summary>
    public bool SetDestText(string text, out string err)
    {
        err = "";
        text = (text ?? "").Trim().ToUpperInvariant();
        if (text == "") { SetDest("", null); return true; }
        if (text.Length >= 4 && Locator.TryToLatLon(text, out var p)) { SetDest(text.Substring(0, 4) + text.Substring(4).ToLowerInvariant(), p); return true; }
        if (text.Length >= 3 && text.Any(char.IsDigit) && text.Any(char.IsLetter) && Resolve(text, "", out p, out var approx, out _)) { SetDest(text, p, approx); return true; }
        err = L.F("Locatore o nominativo non trovato: {0}", text);
        return false;
    }

    // --- previsione di propagazione (linguetta sperimentale)
    public readonly PropSettings Prop = new PropSettings();
    public readonly SpaceWeather SpaceWx = new SpaceWeather();
    public PropTable PropResult;
    public volatile bool PropBusy;
    public event Action PropUpdated;
    string _propKey = "";
    bool _propAgain;

    // --- mappa di copertura VOACAP (livello)
    public PropCoverage Coverage;
    public volatile bool CoverageBusy;
    string _covKey = "";

    /// <summary>Banda della copertura: quella scelta in alto se è una banda HF della tabella, altrimenti 20 m.</summary>
    public int CoverageBand
    {
        get
        {
            int b = Array.IndexOf(PropTable.BandNames, BandFilter ?? "");
            return b >= 0 ? b : Array.IndexOf(PropTable.BandNames, "20m");
        }
    }

    /// <summary>Le impostazioni della previsione che cambiano il calcolo, in una riga (per sapere quando rifarlo).</summary>
    static string PropKey(PropSettings s) => string.Join("|", s.Mode, s.ReqSnr, s.PowerW, s.Noise, s.MinAngleDeg, s.SsnMode, s.SsnManual, s.AntFile, s.AntRotating, s.AntBearing,
        s.Terrain, s.TerrainLoc, s.AntModel, s.AntHeight, s.Ground, string.Join(",", s.BandAnts), s.VoaLibName);

    readonly SemaphoreSlim _wxGate = new SemaphoreSlim(1, 1), _terrGate = new SemaphoreSlim(1, 1);

    /// <summary>Indici solari e Kp: ogni ora, o dopo 10 minuti se mancano. Un solo scaricamento per volta (li chiedono tabella e copertura).</summary>
    async Task LoadIndices()
    {
        await _wxGate.WaitAsync();
        try
        {
            double max = SpaceWx.Ssn.HasValue && SpaceWx.Kp.HasValue ? 60 : 10;
            if ((DateTime.UtcNow - SpaceWx.Loaded).TotalMinutes >= max) await SpaceWx.LoadAsync(Http, CancellationToken.None);
        }
        catch (Exception ex) { ErrorLog.Write("indici solari", ex); }
        finally { _wxGate.Release(); }
    }

    /// <summary>SSN da usare e da dove viene.</summary>
    public double CurrentSsn(PropSettings s, out string src)
    {
        if (s.SsnMode != "manual" && SpaceWx.Ssn.HasValue) { src = SpaceWx.SsnSource; return SpaceWx.Ssn.Value; }
        src = s.SsnMode == "manual" ? L.T("manuale") : L.T("manuale, indici in rete non raggiungibili");
        return s.SsnManual;
    }

    /// <summary>
    /// Terreno vero: mattonelle Copernicus GLO-30 intorno all'antenna (5 km di profilo), scaricate al primo uso in Dati/dem, una
    /// richiesta per volta. Se non si può, si calcola senza terreno; restituisce l'errore.
    /// </summary>
    async Task<string> PrepareTerrain(PropSettings s, LatLon home)
    {
        if (!s.Terrain) return "";
        await _terrGate.WaitAsync();
        try
        {
            Glo30.Folder = Settings.DataDir;
            await Glo30.PrepareAsync(Http, PropForecast.TerrainPos(s, home), 6, CancellationToken.None);
            return "";
        }
        catch (Exception ex) { s.Terrain = false; return ex.Message; }
        finally { _terrGate.Release(); }
    }

    // --- confronto fra previsione e spot dell'ultima ora. In YA-GT la copertura lo prendeva dalla tabella, quindi solo dopo aver
    //     scelto una stazione; qui si fa anche senza destinazione, ogni 10 minuti (Claude, 22/12/2026)
    Dictionary<string, BandCheck> _checks;
    DateTime _checksAt = DateTime.MinValue;
    string _checksKey = "";
    volatile bool _checksBusy;

    /// <summary>
    /// Spot dell'ultima ora per la correzione (chi mi sente e chi sento io), con la posizione: la stessa stazione arrivata da più
    /// fonti conta una volta, con il rapporto più recente (a parità, quello con l'SNR), come in YA-GT. Sulla mappa non si vedono.
    /// </summary>
    List<SpotItem> SpotsForCheck(DateTime now)
    {
        var list = Spots.Snapshot(now, 60).GroupBy(s => (s.Dir == SpotDir.HeardMe ? "M|" : "I|") + s.Other + "|" + s.Band)
                        .Select(g => g.OrderByDescending(s => s.Time).ThenByDescending(s => s.Snr.HasValue).First()).ToList();
        foreach (var s in list) if (!s.HasPos || s.PosApprox) Place(s);   // quelle indicative si riprovano: intanto può essere arrivato il locatore
        return list;
    }

    string ChecksKey(PropSettings s, LatLon home) => home + "|" + PropKey(s) + "|" + CurrentSsn(s, out _).ToString("0.0", CultureInfo.InvariantCulture);

    void RequestChecks(PropSettings s, LatLon home)
    {
        if (!s.Nowcast) { _checks = null; _checksKey = ""; return; }
        if (_checksBusy || PropBusy) return;
        var now = DateTime.UtcNow;
        string key = ChecksKey(s, home);
        // finché non è arrivato nessuno spot si riguarda ogni mezzo minuto
        double wait = _checks != null && _checks.Values.Any(c => c.Spots > 0) ? 10 : 0.5;
        if (key == _checksKey && (now - _checksAt).TotalMinutes < wait) return;
        _checksKey = key; _checksAt = now;
        _checksBusy = true;
        Task.Run(async () =>
        {
            try
            {
                var spots = SpotsForCheck(now);
                if (spots.Count == 0) { _checks = null; return; }
                await PrepareTerrain(s, home);
                _checks = PropForecast.Nowcast(home, s, CurrentSsn(s, out _), now, spots, PropForecast.MyAntenna(s, home, 10, out _));
                PropVerifyLog.Write(_checks, now, MyCall);
            }
            catch (Exception ex) { ErrorLog.Write("confronto con gli spot", ex); }
            finally { _checksBusy = false; }
        });
    }

    /// <summary>Ricalcola la copertura se il livello è acceso ed è cambiata la banda, l'ora o un'impostazione (si chiama ogni secondo).</summary>
    public void RequestCoverage()
    {
        if (!LayerCoverage || CoverageBusy || !Locator.TryToLatLon(MyLoc, out var home)) return;
        var s = Prop.Clone();
        RequestChecks(Prop.Clone(), home);
        var now = DateTime.UtcNow;
        int band = CoverageBand;
        double corr = 0;
        var checks = _checks;
        if (s.Nowcast && checks != null && checks.TryGetValue(PropTable.BandNames[band], out var bc) && bc.WithSnr > 0) corr = bc.Corr;
        string Key() => string.Join("|", home.ToString(), band, now.ToString("yyyyMMddHH"), PropKey(s), s.Reverse, Math.Round(corr), SpaceWx.Ssn);
        if (Key() == _covKey) return;
        _covKey = Key();
        CoverageBusy = true;
        Updated?.Invoke();
        Task.Run(async () =>
        {
            try
            {
                await LoadIndices();
                _covKey = Key();   // con l'SSN appena letto
                await PrepareTerrain(s, home);
                var c = PropCoverage.Compute(home, s, CurrentSsn(s, out _), now, band, corr, CancellationToken.None);
                c.Version = (Coverage?.Version ?? 0) + 1;
                Coverage = c;
            }
            catch (Exception ex) { ErrorLog.Write("mappa di copertura", ex); }
            finally
            {
                CoverageBusy = false;
                Updated?.Invoke();
            }
        });
    }

    /// <summary>
    /// Ricalcola la previsione verso la destinazione se è cambiato qualcosa (o se sono passati 10 minuti, per la correzione con gli
    /// spot). Si chiama ogni secondo: serve alla linguetta Propagazione e al riquadro sulla mappa.
    /// </summary>
    public void RequestProp(bool force = false)
    {
        if (!DestPos.HasValue)
        {
            if (PropResult != null) { PropResult = null; _propKey = ""; PropUpdated?.Invoke(); }
            return;
        }
        var pos = DestPos.Value; var call = DestName;
        var s = Prop.Clone();
        string key = string.Join("|", pos.ToString(), call, PropKey(s), s.Reverse, s.LongPath, s.Nowcast, MyLoc);
        bool stale = PropResult == null || (DateTime.UtcNow - PropResult.Computed).TotalMinutes >= 10 || PropResult.Computed.Hour != DateTime.UtcNow.Hour;
        if (!force && key == _propKey && !stale) return;
        if (PropBusy) { if (force || key != _propKey) _propAgain = true; return; }
        _propKey = key;
        PropBusy = true;
        PropUpdated?.Invoke();
        Task.Run(async () =>
        {
            try
            {
                await LoadIndices();
                double ssn = CurrentSsn(s, out var src);
                string terrErr = await PrepareTerrain(s, Home);
                var now = DateTime.UtcNow;
                var res = PropForecast.Compute(Home, pos, call, s, ssn, src, SpaceWx.Kp, now, SpotsForCheck(now));
                if (s.Nowcast) { _checks = res.Checks; _checksAt = now; _checksKey = ChecksKey(s, Home); }
                PropVerifyLog.Write(res.Checks, now, MyCall);
                if (terrErr != "") res.AntName = L.F("⚠ terreno non disponibile ({0})", terrErr) + (res.AntName != "" ? " · " + res.AntName : "");
                PropResult = DestPos.HasValue ? res : null;   // intanto la destinazione può essere stata tolta
            }
            catch (Exception ex)
            {
                ErrorLog.Write("previsione di propagazione", ex);
                PropResult = new PropTable { Error = ex.Message, Computed = DateTime.UtcNow };
            }
            finally
            {
                PropBusy = false;
                PropUpdated?.Invoke();
                Updated?.Invoke();
                if (_propAgain) { _propAgain = false; RequestProp(true); }
            }
        });
    }

    /// <summary>Doppio clic su una mia decodifica: chiede al programma digitale (via UDP) di chiamare quella stazione.</summary>
    public string RequestCall(string call, string grid)
    {
        if (!UdpEnabled) return L.T("l'ascolto UDP è spento: accendilo nelle Impostazioni");
        var last = Decodes.Snapshot(DateTime.UtcNow, 30).Where(d => d.Call == call).OrderByDescending(d => d.Time).FirstOrDefault();
        return Udp.RequestCall(call, grid ?? "", last);
    }
    /// <summary>Controllo delle impostazioni UDP degli altri programmi all'avvio (si avvisa solo se c'è qualcosa da correggere).</summary>
    public bool UdpCheckAtStart = true;
    /// <summary>UDP secondaria (ADIF) degli altri programmi: "warn" solo avvisi (predefinito), "set" verso Udp2Host:Udp2Port, "off" spenta.</summary>
    public string Udp2Mode = "warn";
    public string Udp2Host = "127.0.0.1";
    public int Udp2Port = 2333;
    /// <summary>Esito del controllo all'avvio quando ha trovato problemi.</summary>
    public event Action<List<UdpDoctor.Finding>> UdpProblems;

    public UdpDoctor.Target UdpTarget() => new UdpDoctor.Target
    {
        ListenHost = Udp.ListenAddress, ListenPort = Udp.ListenPort, Forward = Udp.Forward && UdpEnabled,
        ForwardHost = Udp.ForwardHost, ForwardPort = Udp.ForwardPort,
        SecondaryMode = Udp2Mode, SecondaryHost = Udp2Host, SecondaryPort = Udp2Port,
    };

    public List<UdpDoctor.Finding> CheckUdp() => UdpDoctor.Check(UdpTarget(), QLogPath, null);
    public string LogSources = "";
    public readonly Dictionary<string, TelnetFeed> Feeds = new Dictionary<string, TelnetFeed>();
    public readonly HttpClient Http;

    // --- stazione
    public string MyCall = "";
    public string MyLoc = "";
    public LatLon Home;

    // --- livelli (tutti attivabili a scelta)
    public bool LayerCoverage;
    public int CoverageAlpha = 60;
    public bool LayerStats, LayerGrid, LayerGreyline, LayerKc2g, LayerAurora, LayerDecodes, LayerLotw, LayerQLog, LayerPaths;
    public string Kc2gMetric = "mufd";
    public int Kc2gAlpha = 85, AuroraAlpha = 70;   // percento
    public string LotwTag = "BAND";   // BAND = la banda scelta in alto
    public bool LotwOnlyConfirmed, LotwOnlyEme;
    public bool BubbleCalls = true;
    /// <summary>Grandezza dell'interfaccia in percento (80-150), come in YA-NEC; carattere Inter a 8 punti al 100%.</summary>
    public int UiScale = 100;
    /// <summary>Fattore complessivo: 8/9 (Inter 8 al posto di Segoe UI 9) per la grandezza scelta.</summary>
    public double UiFactor => 8.0 / 9.0 * UiScale / 100.0;

    // --- fonti: gli spot (PSKReporter, RBN, cluster) servono solo a correggere la previsione; l'UDP porta le mie decodifiche
    public bool SrcPsk, SrcRbn, SrcDm4x, SrcCl2, Cl2Skimmer, UdpEnabled;

    // --- filtri e aggiornamento
    public string BandFilter = "";
    public int AgeMin = 30;
    public int RefreshMin = 3;
    public static readonly int[] RefreshChoices = { 1, 3, 5, 10, 15, 30 };
    public static readonly int[] AgeChoices = { 3, 5, 15, 30, 60, 120, 360 };
    public ProjKind Proj = ProjKind.Mercator;
    public string ThemeKey = "chiaro";
    public string QLogPath = "";

    public Frame Current = new Frame();
    public DateTime LastRefresh = DateTime.MinValue;
    public DateTime NextRefresh = DateTime.MinValue;
    public string Status = "";
    public string Call3Status = "";
    /// <summary>"aggiornato da … a …" se un aggiornamento automatico è appena entrato in funzione.</summary>
    public string UpdateMessage;

    /// <summary>Dati pronti per un nuovo disegno (chiamato da un thread qualsiasi).</summary>
    public event Action Updated;
    /// <summary>Cambio di stato delle connessioni (barra di stato).</summary>
    public event Action ConnectionsChanged;

    Timer _timer;
    int _refreshBusy;
    readonly CancellationTokenSource _cts = new CancellationTokenSource();

    public AppState()
    {
        Http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("YA-PROP/" + Version + " (+IC8TEM; ic8tem@gmail.com)");
        LoadSettings();
        L.Init(S.Get("lingua", ""));   // 1.1.0: lingua dell'interfaccia (vuota = quella del sistema)
    }

    public static string Version
    {
        get
        {
            var v = typeof(AppState).Assembly.GetName().Version;
            return v == null ? "1.0.0" : v.Major + "." + v.Minor + "." + v.Build;
        }
    }

    /// <summary>Numero di collaudo delle compilazioni di prova fatte su GitHub (vuoto nelle versioni pubblicate).</summary>
    public static string Collaudo
    {
        get
        {
            try
            {
                foreach (var a in typeof(AppState).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false))
                    if (a is System.Reflection.AssemblyMetadataAttribute m && m.Key == "Collaudo") return m.Value ?? "";
            }
            catch { }
            return "";
        }
    }

    /// <summary>Versione esatta per il titolo e l'About: 1.4.0, oppure 1.4.0-collaudo.812.</summary>
    public static string FullVersion => Collaudo == "" ? Version : Version + "-collaudo." + Collaudo;

    // ------------------------------------------------------------------ impostazioni

    void LoadSettings()
    {
        MyCall = S.Get("call", "").ToUpperInvariant();
        MyLoc = S.Get("loc", "");
        Locator.TryToLatLon(MyLoc, out Home);
        LayerGrid = S.GetBool("layer_grid", true);
        LayerGreyline = S.GetBool("layer_greyline", true);
        LayerKc2g = S.GetBool("layer_kc2g", true);
        LayerAurora = S.GetBool("layer_aurora", false);
        LayerCoverage = S.GetBool("layer_coverage", true);
        CoverageAlpha = Math.Max(10, Math.Min(100, S.GetInt("coverage_alpha", 60)));
        LayerDecodes = S.GetBool("layer_decodes", false);
        LayerLotw = S.GetBool("layer_lotw", false);
        LayerQLog = S.GetBool("layer_qlog", false);
        LayerPaths = S.GetBool("layer_paths", false);
        ClickPaths = S.GetBool("click_paths", true);
        Kc2gMetric = S.Get("kc2g_metric", "mufd");
        Kc2gAlpha = S.GetInt("kc2g_alpha", 85);
        AuroraAlpha = S.GetInt("aurora_alpha", 70);
        LotwTag = S.Get("lotw_tag", "BAND");   // "BAND" = i quadrati seguono la banda scelta in alto
        LayerStats = S.GetBool("layer_stats", true);
        LotwOnlyConfirmed = S.GetBool("lotw_only_confirmed", false);
        LotwOnlyEme = S.GetBool("lotw_only_eme", false);
        BubbleCalls = S.GetBool("bubble_calls", true);
        // di serie solo PSKReporter: YA-PROP può stare aperto insieme a YA-GT senza contendergli né i cluster (che tengono un solo
        // collegamento per nominativo) né la porta UDP 2237
        SrcPsk = S.GetBool("src_psk", true);
        SrcRbn = S.GetBool("src_rbn", false);
        SrcDm4x = S.GetBool("src_dm4x", false);
        SrcCl2 = S.GetBool("src_cl2", false);
        Cl2Skimmer = S.GetBool("cl2_skimmer", true);
        UdpEnabled = S.GetBool("udp", false);
        Udp.ListenAddress = S.Get("udp_addr", "127.0.0.1");
        Udp.ListenPort = S.GetInt("udp_port", 2237);
        Udp.Forward = S.GetBool("udp_forward", false);
        Udp.ForwardHost = S.Get("udp_forward_host", "127.0.0.1");
        Udp.ForwardPort = S.GetInt("udp_forward_port", 2238);
        Udp.ForwardTo = S.Get("udp_forward_to", "");
        BandFilter = S.Get("band", "");
        AgeMin = S.GetInt("age_min", 30);
        RefreshMin = S.GetInt("refresh_min", 3);
        if (Array.IndexOf(RefreshChoices, RefreshMin) < 0) RefreshMin = 3;
        Proj = S.Get("proj", "merc") == "azi" ? ProjKind.Azimuthal : ProjKind.Mercator;
        ThemeKey = S.Get("theme", "chiaro");
        QLogPath = S.Get("qlog_path", "");
        LogSources = string.Join("\n", S.Get("log_sources", "").Split('|'));
        UdpCheckAtStart = S.GetBool("udp_check_start", true);
        Udp2Mode = S.Get("udp2_mode", "warn"); if (Udp2Mode != "set" && Udp2Mode != "off") Udp2Mode = "warn";
        Udp2Host = S.Get("udp2_host", "127.0.0.1");
        Udp2Port = S.GetInt("udp2_port", 2333);
        Updater.Enabled = S.GetBool("auto_update", true);
        Prop.Load(S);
        LoadDest();
        DbCopy.Cleanup();   // via le copie dei database rimaste in Dati se il programma è stato chiuso a metà di una lettura
        UiScale = Math.Max(80, Math.Min(150, S.GetInt("ui_scale", 100)));
    }

    /// <summary>L'ultima destinazione scelta (nome|latitudine|longitudine|1 se indicativa).</summary>
    void LoadDest()
    {
        var p = S.Get("dest", "").Split('|');
        if (p.Length < 3 || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var la) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var lo)) return;
        if (Math.Abs(la) > 90 || Math.Abs(lo) > 180) return;
        DestName = p[0]; DestPos = new LatLon(la, lo); DestApprox = p.Length > 3 && p[3] == "1";
    }

    public void SaveSettings()
    {
        S.Set("dest", DestPos.HasValue ? string.Join("|", DestName.Replace("|", ""), DestPos.Value.Lat.ToString("0.#####", CultureInfo.InvariantCulture),
                                                     DestPos.Value.Lon.ToString("0.#####", CultureInfo.InvariantCulture), DestApprox ? "1" : "0") : "");
        S.Set("call", MyCall); S.Set("loc", MyLoc);
        S.SetBool("layer_grid", LayerGrid); S.SetBool("layer_greyline", LayerGreyline); S.SetBool("layer_kc2g", LayerKc2g);
        S.SetBool("layer_aurora", LayerAurora); S.SetBool("layer_coverage", LayerCoverage); S.SetInt("coverage_alpha", CoverageAlpha);
        S.SetBool("layer_decodes", LayerDecodes); S.SetBool("layer_lotw", LayerLotw); S.SetBool("layer_qlog", LayerQLog); S.SetBool("layer_paths", LayerPaths); S.SetBool("click_paths", ClickPaths);
        S.Set("kc2g_metric", Kc2gMetric); S.SetInt("kc2g_alpha", Kc2gAlpha); S.SetInt("aurora_alpha", AuroraAlpha);
        S.Set("lotw_tag", LotwTag); S.SetBool("layer_stats", LayerStats); S.SetBool("lotw_only_confirmed", LotwOnlyConfirmed); S.SetBool("lotw_only_eme", LotwOnlyEme);
        S.SetBool("bubble_calls", BubbleCalls);
        S.SetBool("src_psk", SrcPsk); S.SetBool("src_rbn", SrcRbn); S.SetBool("src_dm4x", SrcDm4x); S.SetBool("src_cl2", SrcCl2); S.SetBool("cl2_skimmer", Cl2Skimmer);
        S.SetBool("udp", UdpEnabled); S.Set("udp_addr", Udp.ListenAddress); S.SetInt("udp_port", Udp.ListenPort);
        S.SetBool("udp_forward", Udp.Forward); S.Set("udp_forward_host", Udp.ForwardHost); S.SetInt("udp_forward_port", Udp.ForwardPort); S.Set("udp_forward_to", Udp.ForwardTo);
        S.Set("band", BandFilter); S.SetInt("age_min", AgeMin); S.SetInt("refresh_min", RefreshMin);
        S.Set("proj", Proj == ProjKind.Azimuthal ? "azi" : "merc"); S.Set("theme", ThemeKey); S.Set("qlog_path", QLogPath); S.Set("log_sources", string.Join("|", StationLogs.Lines(LogSources))); S.SetBool("udp_check_start", UdpCheckAtStart); S.Set("udp2_mode", Udp2Mode); S.Set("udp2_host", Udp2Host); S.SetInt("udp2_port", Udp2Port); S.SetBool("auto_update", Updater.Enabled);
        Prop.Save(S);
        S.SetInt("ui_scale", UiScale);
        S.Save();
    }

    // ------------------------------------------------------------------ avvio

    /// <summary>Imposta nominativo e locatore scelti nella finestra di avvio.</summary>
    public void SetStation(string call, string loc)
    {
        MyCall = (call ?? "").Trim().ToUpperInvariant();
        MyLoc = (loc ?? "").Trim();
        if (MyLoc.Length == 6) MyLoc = MyLoc.Substring(0, 4).ToUpperInvariant() + MyLoc.Substring(4).ToLowerInvariant();
        Locator.TryToLatLon(MyLoc, out Home);
        SaveSettings();
    }

    public void Start()
    {
        BaseMap.Load();
        Task.Run(() =>
        {
            try
            {
                var dirs = new[] { Settings.HomeDir, Settings.AppDir, Settings.DataDir, Directory.GetCurrentDirectory() }.Distinct().ToArray();
                CallDb.Load(dirs.Select(d => Path.Combine(d, "CALL3.TXT")));
                Cty.Load(dirs.Select(d => Path.Combine(d, "cty.dat")).FirstOrDefault(File.Exists) ?? "");
                G7Lookup.Found = (c, l) => CallDb.Learn(c, l);
                _ = G7Lookup.RunAsync(Http, () => { }, _cts.Token);
                _ = Call3LoopAsync(_cts.Token);
                Lotw.LoadCached();
            }
            catch (Exception ex) { ErrorLog.Write("avvio", ex); }
            RefreshNow();
            if (UdpCheckAtStart && UdpEnabled && Environment.GetEnvironmentVariable("YAPROP_SKIPSTART") != "1")
                try { var r = CheckUdp(); if (r.Any(x => !x.Ok)) UdpProblems?.Invoke(r); } catch (Exception ex) { ErrorLog.Write("verifica UDP", ex); }
        });
        Mqtt.MyCall = MyCall;
        Mqtt.Spot += OnSpot;
        Mqtt.StateChanged += () => ConnectionsChanged?.Invoke();
        Udp.Decoded += d => { Decodes.Add(d); };
        Udp.QsoLogged += q => { lock (_live) _live.Add(q); };
        Udp.StateChanged += () => ConnectionsChanged?.Invoke();
        // cluster telnet: indirizzi fissi (DM4X come in LIVETROPOVHF; secondo cluster DXMAPS con la rete skimmer attivabile)
        AddFeed("rbn", "RBN", "telnet.reversebeacon.net", 7000, "");
        AddFeed("rbn2", "RBN", "telnet.reversebeacon.net", 7001, "");
        AddFeed("dm4x", "DM4X", "dm4x.ddns.net", 8500, "");
        AddFeed("cl2", "CL2", "dxmaps.com", 7300, Cl2Skimmer ? "set/skimmer" : "set/noskimmer");
        if (Environment.GetEnvironmentVariable("YAPROP_DEMO") == "1") InjectDemo();
        ApplySources();
        ScheduleTimer();
        UpdateMessage = Updater.CleanAfterStart();
        Updater.Start();
    }

    void AddFeed(string id, string src, string host, int port, string cmds)
    {
        var f = new TelnetFeed { Id = id, Src = src, Host = host, Port = port, Cmds = cmds, Reconnect = true };
        f.LineReceived += line => OnClusterLine(src, line);
        f.StateChanged += () => ConnectionsChanged?.Invoke();
        Feeds[id] = f;
    }

    /// <summary>Accende o spegne le fonti secondo le caselle.</summary>
    public void ApplySources()
    {
        if (SrcPsk && !string.IsNullOrEmpty(MyCall)) Mqtt.Connect(); else if (Mqtt.Wanted) Mqtt.Disconnect();
        void F(string id, bool on) { var f = Feeds[id]; if (on && !string.IsNullOrEmpty(MyCall)) f.Connect(MyCall); else if (f.Wanted) f.Disconnect(); }
        F("rbn", SrcRbn); F("rbn2", SrcRbn); F("dm4x", SrcDm4x); F("cl2", SrcCl2);
        if (UdpEnabled) { if (!Udp.Running) Udp.Start(); } else Udp.Stop();
        ConnectionsChanged?.Invoke();
    }

    public void SetSkimmer(bool on)
    {
        Cl2Skimmer = on;
        var f = Feeds["cl2"];
        f.Cmds = on ? "set/skimmer" : "set/noskimmer";
        if (f.Connected) f.Send(f.Cmds);
        SaveSettings();
    }

    public void RestartUdp() { Udp.Stop(); if (UdpEnabled) Udp.Start(); ConnectionsChanged?.Invoke(); }

    void OnClusterLine(string src, string line)
    {
        try
        {
            var s = ClusterParser.Parse(line, src, MyCall, DateTime.UtcNow);
            if (s == null) return;
            // DM4X/RBN: il locatore di chi spotta, a 6 caratteri, è dichiarato dalla stazione stessa → correzione in CALL3.TXT
            if (s.RxGrid.Length == 6 && (src == "DM4X" || src == "RBN")) CallDb.SetCluster(ClusterParser.SkimmerBase(s.Rx), s.RxGrid);
            Spots.Add(s);
        }
        catch { }
    }

    void OnSpot(SpotItem s)
    {
        // locatori a 6 caratteri imparati dal vivo entrano in CALL3.TXT (solo se il nominativo non c'è o ha 4 caratteri)
        if (s.TxGrid.Length == 6) CallDb.Learn(s.Tx, s.TxGrid);
        if (s.RxGrid.Length == 6) CallDb.Learn(ClusterParser.SkimmerBase(s.Rx), s.RxGrid);
        Spots.Add(s);
    }

    // ------------------------------------------------------------------ aggiornamento periodico

    public void SetRefresh(int minutes)
    {
        if (Array.IndexOf(RefreshChoices, minutes) < 0) return;
        RefreshMin = minutes;
        SaveSettings();
        ScheduleTimer();
    }

    void ScheduleTimer()
    {
        var period = TimeSpan.FromMinutes(RefreshMin);
        NextRefresh = DateTime.UtcNow + period;
        if (_timer == null) _timer = new Timer(_ => RefreshNow(false), null, period, period);
        else _timer.Change(period, period);
    }

    /// <summary>Aggiorna i dati (scarica ciò che serve) e rifà la fotografia per la mappa; manual = pulsante "Aggiorna ora".</summary>
    public void RefreshNow(bool manual = false)
    {
        if (Interlocked.Exchange(ref _refreshBusy, 1) == 1) return;
        Task.Run(async () =>
        {
            try
            {
                var ct = _cts.Token;
                var jobs = new List<Task>();
                if (SrcPsk && !string.IsNullOrEmpty(MyCall))
                    jobs.Add(Task.Run(async () => { foreach (var s in await PskHttp.FetchAsync(Http, MyCall, 60, ct)) OnSpot(s); }));
                // KC2G e NOAA non si riscaricano a ogni aggiornamento: qui KC2G è acceso di serie e i loro dati cambiano più lentamente (Claude, 22/12/2026)
                if (LayerKc2g && (Kc2g.Metric != Kc2gMetric || (DateTime.UtcNow - Kc2g.Loaded).TotalMinutes >= (manual ? 1 : 10))) jobs.Add(Kc2g.LoadAsync(Http, Kc2gMetric, ct));
                if (LayerAurora && (DateTime.UtcNow - Aurora.Loaded).TotalMinutes >= (manual ? 1 : 5)) jobs.Add(Aurora.LoadAsync(Http, ct));
                // gli indici per conto loro: un servizio lento non deve fermare le decodifiche
                _ = Task.Run(async () => { await LoadIndices(); Updated?.Invoke(); });
                if (LayerQLog || LayerLotw) jobs.Add(Task.Run(() => QLog.Load(QLogPath)));
                if (LayerQLog || LayerLotw) jobs.Add(Task.Run(() => Logs.LoadAsync(LogSources, Http, ct)));
                try { await Task.WhenAll(jobs); } catch { }
                Spots.Prune(DateTime.UtcNow, 90);
                Decodes.Prune(DateTime.UtcNow, Math.Max(AgeMin, 120));
                BuildFrame();
                _ = Task.Run(() => CallDb.Save());
                LastRefresh = DateTime.UtcNow;
                NextRefresh = LastRefresh + TimeSpan.FromMinutes(RefreshMin);
                Status = StatusText();
            }
            catch (Exception ex) { ErrorLog.Write("aggiornamento", ex); }
            finally { Interlocked.Exchange(ref _refreshBusy, 0); }
            Updated?.Invoke();
        });
    }

    /// <summary>Rifà solo la fotografia (cambio di filtro o di livello), senza scaricare.</summary>
    public void Rebuild()
    {
        Task.Run(() =>
        {
            try { BuildFrame(); } catch (Exception ex) { ErrorLog.Write("disegno", ex); }
            Updated?.Invoke();
        });
    }

    /// <summary>Posizione di una stazione: locatore ricevuto (6 caratteri), CALL3.TXT, locatore a 4 caratteri, cty.dat.</summary>
    public bool Resolve(string call, string grid, out LatLon pos, out bool approx, out string src)
    {
        approx = false; src = "";
        pos = default(LatLon);
        grid = (grid ?? "").Trim();
        if (grid.Length >= 6 && Locator.TryToLatLon(grid.Substring(0, 6), out pos)) { src = "spot"; return true; }
        var db = CallDb.Lookup(call);
        if (db == "") db = CallDb.Lookup(ClusterParser.SkimmerBase(call));
        if (db.Length >= 6 && (grid.Length < 4 || db.StartsWith(grid.Substring(0, 4), StringComparison.OrdinalIgnoreCase)) && Locator.TryToLatLon(db, out pos)) { src = "call3"; return true; }
        if (db.Length < 6 && !string.IsNullOrEmpty(call)) G7Lookup.Request(ClusterParser.SkimmerBase(call));
        if (grid.Length >= 4 && Locator.TryToLatLon(grid.Substring(0, 4), out pos)) { src = "spot"; return true; }
        if (db.Length >= 4 && Locator.TryToLatLon(db, out pos)) { src = "call3"; return true; }
        if (Cty.TryLookup(call, out pos, out _)) { approx = true; src = "cty"; return true; }
        return false;
    }

    void Place(SpotItem s)
    {
        if (Resolve(s.Other, s.OtherGrid, out var p, out var approx, out var src))
        {
            s.Pos = p; s.HasPos = true; s.PosApprox = approx; s.PosSource = src;
            s.Km = Geo.DistKm(Home, p); s.Az = Geo.Azimuth(Home, p);
        }
    }

    public void BuildFrame()
    {
        var now = DateTime.UtcNow;
        var f = new Frame { Utc = now };
        f.CheckSpots = Prop.Nowcast ? SpotsForCheck(now).Count(s => s.HasPos && !s.PosApprox && Array.IndexOf(PropTable.BandNames, s.Band) >= 0) : 0;
        foreach (var d in Decodes.Snapshot(now, AgeMin))
        {
            if (BandFilter != "" && d.Band != BandFilter) continue;
            if (Resolve(d.Call, d.Grid, out var p, out var approx, out _)) { d.Pos = p; d.HasPos = true; d.PosApprox = approx; d.Km = Geo.DistKm(Home, p); d.Az = Geo.Azimuth(Home, p); f.Decodes.Add(d); }
        }
        if (LayerLotw)
        {
            var tag = EffectiveLotwTag;
            // i quadrati si colorano con LoTW/ADIF e, se c'è, anche con il log di QLog
            var logQ = LogQsos();
            f.Squares = Lotw.BuildSquares(tag, LotwOnlyConfirmed, LotwOnlyEme, logQ.Count > 0 ? logQ : null);
            f.SquaresGrey = LotwLog.GreyTab(tag);
            f.SquaresTitle = tag == "ALL" ? L.T("tutte le bande") : tag == "G:1" ? "HF 80-10 m" : tag == "G:2" ? "VHF" : tag == "G:3" ? L.T("UHF e oltre") : tag.Substring(2);
        }
        f.Stats = ComputeStats(f);
        if (LayerQLog)
        {
            var qs = LogQsos();
            if (BandFilter != "") qs = qs.Where(q => q.Band == BandFilter).ToList();
            foreach (var g in qs.GroupBy(q => q.Call))
            {
                var grid = g.Select(q => q.Grid).OrderByDescending(x => x.Length).FirstOrDefault() ?? "";
                if (!Resolve(g.Key, grid, out var p, out var approx, out _)) continue;
                f.QLog.Add(new QLogPoint
                {
                    Call = g.Key, Pos = p, Approx = approx, Lotw = g.Any(q => q.Lotw), Qsl = g.Any(q => q.Qsl), Qsos = g.Count(),
                    Bands = string.Join(" ", g.Select(q => q.Band).Distinct().OrderBy(Bands.Order)),
                });
            }
        }
        Current = f;
    }

    readonly List<QsoRecord> _live = new List<QsoRecord>();

    /// <summary>Il log di QLog, gli altri log di stazione più i QSO appena registrati arrivati via UDP (finché il log non li ha nel database).</summary>
    public List<QsoRecord> LogQsos()
    {
        var baseList = QLog.Qsos;
        var l4 = Logs.Qsos;
        List<QsoRecord> live;
        lock (_live) live = _live.ToList();
        if (live.Count == 0 && l4.Count == 0) return baseList;
        var have = new Dictionary<string, QsoRecord>();
        var list = new List<QsoRecord>();
        foreach (var q in baseList.Concat(l4).Concat(live))
        {
            if (have.TryGetValue(q.Key, out var o))
            {
                // stesso QSO in due log: si tengono le conferme di entrambi
                if (q.Lotw && !o.Lotw || q.Qsl && !o.Qsl)
                {
                    var m = new QsoRecord { Call = o.Call, Band = o.Band, Mode = o.Mode, PropMode = o.PropMode, Date = o.Date, Time = o.Time, Grid = o.Grid, Grids = o.Grids, Lotw = o.Lotw || q.Lotw, Qsl = o.Qsl || q.Qsl };
                    list[list.IndexOf(o)] = m; have[q.Key] = m;
                }
                continue;
            }
            have[q.Key] = q; list.Add(q);
        }
        return list;
    }

    /// <summary>Gruppo dei quadrati: "BAND" segue la banda scelta in alto (tutte le bande se non è scelta).</summary>
    public string EffectiveLotwTag => LotwTag == "BAND" ? (BandFilter == "" ? "ALL" : "B:" + BandFilter) : LotwTag;

    DirStats Dir(IEnumerable<(string call, LatLon pos, bool approx, double km, int? snr)> items)
    {
        var d = new DirStats();
        var sq = new HashSet<string>(); var cty = new HashSet<string>();
        foreach (var it in items)
        {
            d.Stations++;
            var g4 = Locator.FromLatLon(it.pos.Lat, it.pos.Lon); if (!it.approx && g4.Length >= 4) sq.Add(g4.Substring(0, 4).ToUpperInvariant());
            if (Cty.TryLookup(it.call, out _, out var c)) cty.Add(c);
            if (it.km > d.MaxKm) { d.MaxKm = it.km; d.MaxCall = it.call; }
            if (it.snr.HasValue && (!d.BestSnr.HasValue || it.snr.Value > d.BestSnr.Value)) { d.BestSnr = it.snr; d.BestCall = it.call; }
        }
        d.Squares = sq.Count; d.Countries = cty.Count;
        return d;
    }

    FrameStats ComputeStats(Frame f)
    {
        var s = new FrameStats { Band = BandFilter == "" ? L.T("tutte le bande") : BandFilter };
        s.Decodes = Dir(f.Decodes.Select(x => (x.Call, x.Pos, x.PosApprox, x.Km, (int?)x.Snr)));
        if (LayerLotw && f.Squares.Count > 0)
        {
            s.HasSquares = true;
            s.SqWorked = f.Squares.Count;
            s.SqConfirmed = f.Squares.Values.Count(q => q.Lotw || q.Qsl);
            s.SqLotw = f.Squares.Values.Count(q => q.Lotw);
            s.SqAllHf = f.SquaresGrey ? f.Squares.Values.Count(q => q.AllHf) : 0;
        }
        return s;
    }

    public string StatusText()
    {
        var parts = new List<string>();
        if (Prop.Nowcast) parts.Add(L.F("{0} spot dell'ultima ora per la correzione", Current.CheckSpots));
        if (UdpEnabled) parts.Add(L.T("Mie decodifiche (UDP)") + " " + Current.Decodes.Count);
        if (CallDb.Ready) parts.Add($"CALL3.TXT {CallDb.Count:N0}");
        if (LayerKc2g && Kc2g.Status != "") parts.Add(Kc2g.Status);
        if (LayerAurora && Aurora.Status != "") parts.Add(Aurora.Status);
        if (LayerQLog && QLog.Status != "") parts.Add(QLog.Status);
        if ((LayerQLog || LayerLotw) && Logs.Status != "") parts.Add(Logs.Status);
        if (LayerLotw && Lotw.Status != "") parts.Add(Lotw.Status);
        if (G7Lookup.Pending > 0) parts.Add(L.F("G7VRD in coda {0}", G7Lookup.Pending));
        return string.Join("  ·  ", parts);
    }

    /// <summary>
    /// Stato dei collegamenti nella barra in basso (base comune IC8TEM, V4): ● collegato, ○ no; se non è collegato o non arriva
    /// niente da più di 10 minuti si vedono l'ora dell'ultimo dato e l'errore. Mai finestre per gli errori di rete.
    /// </summary>
    public string ConnectionsText()
    {
        string Hm(DateTime t) => t == default ? "—" : t.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        string On(bool wanted, bool ok, string name, DateTime last, string err)
        {
            if (!wanted) return "";
            string r = name + (ok ? " ●" : " ○");
            bool old = last != default && (DateTime.UtcNow - last).TotalMinutes > 10;
            if (!ok || old) r += " (" + L.F("ultimo dato {0}", Hm(last)) + (!string.IsNullOrEmpty(err) ? " ⚠ " + err : "") + ")";
            return r;
        }
        var rbn = Feeds["rbn"].Connected || !Feeds["rbn2"].Connected ? Feeds["rbn"] : Feeds["rbn2"];
        var l = new List<string>
        {
            On(Mqtt.Wanted, Mqtt.Connected, "PSKReporter", Mqtt.LastData, Mqtt.LastError),
            On(Feeds["rbn"].Wanted, Feeds["rbn"].Connected || Feeds["rbn2"].Connected, "RBN", new[] { Feeds["rbn"].LastData, Feeds["rbn2"].LastData }.Max(), rbn.LastError),
            On(Feeds["dm4x"].Wanted, Feeds["dm4x"].Connected, "DM4X", Feeds["dm4x"].LastData, Feeds["dm4x"].LastError),
            On(Feeds["cl2"].Wanted, Feeds["cl2"].Connected, "DXMAPS" + (Cl2Skimmer ? "+skimmer" : ""), Feeds["cl2"].LastData, Feeds["cl2"].LastError),
            UdpEnabled ? (Udp.Running ? $"UDP {Udp.ListenPort} ●" + (Udp.Forward ? L.F(" ⇄ {0} inoltro {1}/{2}", Udp.ForwardPort, Udp.Forwarded, Udp.Returned) : "") + (Udp.Logged > 0 ? $" · QSO {Udp.Logged}" : "") + (Udp.LastError != "" ? " ⚠ " + Udp.LastError : "") : "UDP ○ " + Udp.LastError) : "",
        };
        return string.Join("   ", l.Where(x => x != ""));
    }

    /// <summary>Pulsante Riconnetti della barra in basso: riapre subito i collegamenti attivi (PSKReporter, RBN, cluster).</summary>
    public void ReconnectAll()
    {
        try { Mqtt.Reconnect(); } catch { }
        foreach (var f in Feeds.Values) try { f.Restart(); } catch { }
        ConnectionsChanged?.Invoke();
    }

    // ------------------------------------------------------------------ CALL3.TXT dalle fonti (controllo ogni 6 ore)

    DateTime Call3Last
    {
        get => DateTime.TryParse(S.Get("call3_last", ""), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : DateTime.MinValue;
        set => S.Set("call3_last", value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
    }

    async Task Call3LoopAsync(CancellationToken ct)
    {
        // il CALL3.TXT del pacchetto è appena fuso: la prima volta si conta da adesso
        if (Call3Last == DateTime.MinValue) { Call3Last = DateTime.UtcNow; S.Save(); }
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromHours(6), ct); } catch { return; }
            if (DateTime.UtcNow - Call3Last < TimeSpan.FromDays(7)) continue;
            await UpdateCall3Async();
        }
    }

    int _call3Busy;

    /// <summary>
    /// Riscrive CALL3.TXT dalle fonti (WSJT-X Improved, W7GJ, JTDX), come LIVETROPOVHF e MSHV-IC8TEM: salva il vecchio come
    /// CALL3.bak; voci a mano e correzioni dal cluster restano in cima.
    /// </summary>
    public async Task<bool> UpdateCall3Async()
    {
        if (Interlocked.Exchange(ref _call3Busy, 1) == 1) return false;
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("YA-PROP/" + Version);
                var built = await Call3Sources.BuildAsync(http, CallDb.BodySnapshot(), m => Call3Status = m);
                var dest = CallDb.TargetPath;
                if (File.Exists(dest))
                {
                    File.SetAttributes(dest, FileAttributes.Normal);
                    var bak = Path.ChangeExtension(dest, ".bak");
                    if (File.Exists(bak)) File.SetAttributes(bak, FileAttributes.Normal);
                    File.Copy(dest, bak, true);
                }
                CallDb.ReplaceBody(built.header, built.body);
                if (!await Task.Run(() => CallDb.Save(true))) throw new IOException(CallDb.Error);
                Call3Last = DateTime.UtcNow;
                S.Save();
                Call3Status = $"CALL3.TXT riscritto: {CallDb.Count:N0} nominativi — {built.summary}";
                return true;
            }
        }
        catch (Exception ex) { Call3Status = "Aggiornamento di CALL3.TXT non riuscito: " + ex.Message; return false; }
        finally { Interlocked.Exchange(ref _call3Busy, 0); }
    }

    /// <summary>
    /// Solo per la prova automatica (variabile d'ambiente YAPROP_DEMO=1): qualche spot per la correzione, qualche decodifica e
    /// qualche QSO di esempio, per fotografare la previsione e i livelli anche quando nessuno sta ascoltando il nominativo di prova.
    /// </summary>
    public void InjectDemo()
    {
        var now = DateTime.UtcNow;
        var heard = new[] { ("W1AW", "FN31pr", -12, "20m"), ("JA1YXP", "PM95vq", -18, "20m"), ("VK2IO", "QF56od", -20, "20m"), ("PY2SEX", "GG66qn", -8, "15m"),
                            ("ZS6KN", "KG44df", -15, "20m"), ("G4ABC", "IO91wm", 3, "40m"), ("DL1KJ", "JO62qm", -3, "40m"), ("UA9CGL", "MO06ab", -10, "20m"),
                            ("K6XX", "CM87um", -22, "20m"), ("LU1AA", "GF05tj", -16, "15m"), ("OH2BH", "KP20le", -6, "20m") };
        int i = 0;
        foreach (var h in heard)
            Spots.Add(new SpotItem { Time = now.AddMinutes(-i++), Source = "PSK", Dir = SpotDir.HeardMe, Tx = MyCall, Rx = h.Item1, RxGrid = h.Item2, Snr = h.Item3, Band = h.Item4, Mode = "FT8", FreqKHz = 14074 });
        foreach (var h in new[] { ("VE3NEA", "FN03ai", -14), ("4X1MK", "KM72jb", -9), ("RA3AUU", "KO85ts", -1), ("5B4AHJ", "KM64lr", -19) })
            Spots.Add(new SpotItem { Time = now.AddMinutes(-i++), Source = "PSK", Dir = SpotDir.IHeard, Tx = h.Item1, Rx = MyCall, TxGrid = h.Item2, Snr = h.Item3, Band = "20m", Mode = "FT8", FreqKHz = 14074 });
        // qualche QSO di esempio per i quadrati colorati (lavorato / LoTW / QSL)
        lock (Lotw.Lock)
        {
            int k = 0;
            foreach (var g in new[] { "JN70", "JN61", "JN63", "JN54", "JO62", "IO91", "IN80", "KM18", "KN04", "FN31", "PM95", "QF56", "KP20", "JN95", "JN88", "IM58", "KO85", "GG66" })
            {
                var q = new QsoRecord { Call = "DEMO" + k, Band = k % 3 == 0 ? "40m" : "20m", Date = "20261222", Time = (1000 + k).ToString(), Grid = g, Lotw = k % 3 == 1, Qsl = k % 3 == 2 };
                q.AddGrid(g); Lotw.Qsos.Add(q); k++;
            }
        }
        foreach (var d in new[] { ("SV1ABC", "KM18", -7), ("9A2AA", "JN95", -13), ("OE1XYZ", "JN88", 2), ("CT1AAA", "IM58", -17), ("EA8AH", "IL18", -11), ("UA3ABC", "KO85", -4) })
            Decodes.Add(new Decode { Time = now, Band = "20m", Mode = "FT8", Snr = d.Item3, Call = d.Item1, Grid = d.Item2, Message = "CQ " + d.Item1 + " " + d.Item2 });
    }

    public void Shutdown()
    {
        try { _cts.Cancel(); } catch { }
        try { _timer?.Dispose(); } catch { }
        try { Mqtt.Disconnect(); } catch { }
        foreach (var f in Feeds.Values) try { f.Disconnect(); } catch { }
        try { Udp.Stop(); } catch { }
        try { CallDb.Save(true); } catch { }
        try { Updater.Stop(); } catch { }
        SaveSettings();
    }
}
