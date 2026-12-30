// Previsione di propagazione HF verso la destinazione scelta (linguetta sperimentale), sul motore VOACAP portato
// da DVOACAP: tabella 24 ore × bande per via corta e via lunga, con l'indice solare del giorno (eSSN di KC2G) e
// una correzione presa dagli spot dell'ultima ora ("previsto contro ascoltato").
using System.Globalization;
using System.Text.Json;
using YaProp.Core.Prop;

namespace YaProp.Core;


/// <summary>Parametri della previsione (si salvano nelle impostazioni).</summary>
public sealed class PropSettings
{
    public static readonly string[] Modes = { "FT8", "FT4", "CW", "SSB" };
    /// <summary>SNR richiesto in 2500 Hz, come lo riporta WSJT-X.</summary>
    public static readonly double[] ModeSnr = { -21, -17, -15, 3 };
    /// <summary>Rumore artificiale a 3 MHz (-dBW in 1 Hz) secondo VOACAP.</summary>
    public static readonly double[] NoiseValues = { 140.4, 144.7, 150.0, 163.6 };
    public static readonly string[] NoiseNames = { "Industriale", "Residenziale", "Rurale", "Isolato" };

    public int Mode;
    public double ReqSnr = -21;
    public double PowerW = 100;
    public int Noise = 1;
    public double MinAngleDeg = 3;
    public bool Reverse;          // false = io trasmetto, lui riceve; true = lui trasmette, io ricevo
    public bool LongPath;
    /// <summary>Via corta e via lunga insieme: in ogni casella la più favorevole (richiesta di IK6BFH, 30/12/2026).</summary>
    public bool Compare;
    public string SsnMode = "auto"; // auto o manual
    public double SsnManual = 100;
    public string AntFile = "";
    /// <summary>Antenna della raccolta di VOACAP (nome come default/ccir.017), per il modello AntModels.VoaLib.</summary>
    public string VoaLibName = "";
    /// <summary>Nome dell'antenna importata da YA-NEC, per il modello AntModels.Nec.</summary>
    public string NecName = "";
    public bool AntRotating = true;
    public double AntBearing;
    public bool Nowcast = true;
    /// <summary>La mia antenna sul terreno vero (calcolo alla HFTA di YA-NEC su Copernicus GLO-30).</summary>
    public bool Terrain;
    public string TerrainLoc = "";       // locatore preciso dell'antenna (vuoto = quello della stazione)
    /// <summary>Quota del sito in metri scritta a mano; NaN = quella di Copernicus.</summary>
    public double TerrainSite = double.NaN;
    /// <summary>Mia antenna: indice di AntModels.Names (isotropa, antenne pronte o file VOACAP).</summary>
    public int AntModel;
    public double AntHeight = 10;        // m sul suolo (base per le verticali: 0 = a terra)
    public int Ground = 2;               // indice di AntModels.GroundNames (suolo medio)
    /// <summary>Antenna per banda (come PropTable.BandNames): "modello:altezza:direzione", vuoto = come la mia antenna. Il modello può mancare
    /// (solo la direzione è diversa); direzione: "R" = rotativa, gradi = fissa, vuota = come la mia antenna.</summary>
    public string[] BandAnts = new string[10];

    /// <summary>Modello e altezza per la banda b (quelli generali se la banda non ha un'antenna sua).</summary>
    public (int Model, double Height) BandAnt(int b)
    {
        var v = b >= 0 && b < BandAnts.Length ? BandAnts[b] : null;
        if (!string.IsNullOrWhiteSpace(v))
        {
            var p = v.Split(':');
            if (int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) && m >= 0 && m < AntModels.Names.Length)
            {
                double h = AntHeight;
                if (p.Length > 1 && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var hv)) h = hv;
                return (m, Math.Max(0, Math.Min(300, h)));
            }
        }
        return (AntModel, AntHeight);
    }

    /// <summary>Direzione dell'antenna della banda: rotativa, oppure fissa sui gradi indicati.</summary>
    public (bool Rotating, double Bearing) BandDir(int b)
    {
        var p = (b >= 0 && b < BandAnts.Length ? BandAnts[b] ?? "" : "").Split(':');
        if (p.Length > 2 && p[2] == "R") return (true, AntBearing);
        if (p.Length > 2 && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var az)) return (false, ((az % 360) + 360) % 360);
        return (AntRotating, AntBearing);
    }

    /// <summary>Scelta della finestra «Antenne per banda»: 0 = come la mia antenna, 1 = rotativa, 2 = fissa.</summary>
    public int BandDirChoice(int b)
    {
        var p = (b >= 0 && b < BandAnts.Length ? BandAnts[b] ?? "" : "").Split(':');
        return p.Length < 3 || p[2] == "" ? 0 : p[2] == "R" ? 1 : 2;
    }

    /// <summary>La banda ha un modello suo (e non solo una direzione).</summary>
    public bool BandOwnModel(int b) => b >= 0 && b < BandAnts.Length && int.TryParse((BandAnts[b] ?? "").Split(':')[0], out _);

    /// <summary>Compone la voce di una banda: model -1 = come la mia antenna.</summary>
    public static string BandText(int model, double height, int dir, double bearing)
    {
        string d = dir == 1 ? "R" : dir == 2 ? (((bearing % 360) + 360) % 360).ToString("0.#", CultureInfo.InvariantCulture) : "";
        if (model < 0) return d == "" ? "" : "::" + d;
        return model.ToString(CultureInfo.InvariantCulture) + ":" + height.ToString("0.##", CultureInfo.InvariantCulture) + (d == "" ? "" : ":" + d);
    }

    /// <summary>Le stesse impostazioni con la direzione della banda b (per costruirne l'antenna).</summary>
    internal PropSettings ForBand(int b)
    {
        var (rot, az) = BandDir(b);
        if (rot == AntRotating && az == AntBearing) return this;
        var c = Clone(); c.AntRotating = rot; c.AntBearing = az; return c;
    }

    /// <summary>L'antenna della banda in parole ("dipolo a 10 m").</summary>
    public string AntText(int b) { var (m, h) = BandAnt(b); 
        if (m != AntModels.Nec) return AntModels.Describe(m, h);
        // banda senza lobo: lo si dice, perché lì si calcola con l'isotropa
        if (b >= 0 && NecLobes.Of(NecName).All(n => n.Band != b)) return L.F("isotropa: manca il lobo dei {0}", PropTable.BandNames[b]);
        return NecName != "" ? NecName : AntModels.Describe(m, h);
    }

    public bool PerBand => BandAnts.Any(v => !string.IsNullOrWhiteSpace(v));

    public void Load(Settings s)
    {
        Mode = Math.Max(0, Math.Min(Modes.Length - 1, s.GetInt("prop_mode", 0)));
        ReqSnr = s.GetDouble("prop_req_snr", ModeSnr[Mode]);
        PowerW = Math.Max(0.1, s.GetDouble("prop_power", 100));
        Noise = Math.Max(0, Math.Min(NoiseValues.Length - 1, s.GetInt("prop_noise", 1)));
        MinAngleDeg = s.GetDouble("prop_min_angle", 3);
        Reverse = s.GetBool("prop_reverse", false);
        LongPath = s.GetBool("prop_lp", false);
        Compare = s.GetBool("prop_sp_lp", false);
        SsnMode = s.Get("prop_ssn_mode", "auto");
        SsnManual = s.GetDouble("prop_ssn", 100);
        AntFile = s.Get("prop_ant", "");
        NecName = s.Get("prop_nec_name", "");
        AntRotating = s.GetBool("prop_ant_rot", true);
        AntBearing = s.GetDouble("prop_ant_bearing", 0);
        Nowcast = s.GetBool("prop_nowcast", true);
        Terrain = s.GetBool("prop_terrain", false);
        TerrainLoc = s.Get("prop_terrain_loc", "");
        TerrainSite = double.TryParse(s.Get("prop_terrain_site", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var ts) ? ts : double.NaN;
        VoaLibName = s.Get("prop_voa_ant", "");
        AntModel = Math.Max(0, Math.Min(AntModels.Names.Length - 1, s.GetInt("prop_ant_model", 0)));
        AntHeight = s.GetDouble("prop_ant_h", 10);
        AntHeight = Math.Max(0, Math.Min(300, AntHeight));
        Ground = Math.Max(0, Math.Min(AntModels.GroundNames.Length - 1, s.GetInt("prop_ground", 2)));
        var ba = s.Get("prop_band_ant", "").Split('|');
        BandAnts = new string[PropTable.BandNames.Length];
        for (int i = 0; i < BandAnts.Length; i++) BandAnts[i] = i < ba.Length ? ba[i].Trim() : "";
    }

    public void Save(Settings s)
    {
        s.SetInt("prop_mode", Mode); s.SetDouble("prop_req_snr", ReqSnr); s.SetDouble("prop_power", PowerW);
        s.SetInt("prop_noise", Noise); s.SetDouble("prop_min_angle", MinAngleDeg); s.SetBool("prop_reverse", Reverse);
        s.SetBool("prop_lp", LongPath); s.SetBool("prop_sp_lp", Compare); s.Set("prop_ssn_mode", SsnMode); s.SetDouble("prop_ssn", SsnManual);
        s.Set("prop_ant", AntFile); s.SetBool("prop_ant_rot", AntRotating); s.SetDouble("prop_ant_bearing", AntBearing);
        s.SetBool("prop_nowcast", Nowcast);
        s.SetBool("prop_terrain", Terrain); s.Set("prop_terrain_loc", TerrainLoc);
        s.Set("prop_terrain_site", double.IsNaN(TerrainSite) ? "" : TerrainSite.ToString("0.#", CultureInfo.InvariantCulture));
        s.Set("prop_voa_ant", VoaLibName ?? ""); s.Set("prop_nec_name", NecName ?? "");
        s.SetInt("prop_ant_model", AntModel); s.SetDouble("prop_ant_h", AntHeight); s.SetInt("prop_ground", Ground);
        s.Set("prop_band_ant", string.Join("|", BandAnts.Select(v => v ?? "")));
    }

    public PropSettings Clone()
    {
        var c = (PropSettings)MemberwiseClone();
        c.BandAnts = (string[])BandAnts.Clone();
        return c;
    }
}

/// <summary>Indici solari e geomagnetici del giorno: eSSN di KC2G (o SSN mensile previsto dal NOAA) e Kp.</summary>
public sealed class SpaceWeather
{
    public double? Ssn;
    public string SsnSource = "";
    public DateTime SsnTime;
    /// <summary>Vero se l'SSN viene da KC2G (già ricavato dalle ionosonde); falso se è la previsione mensile del NOAA.</summary>
    public bool FromKc2g;
    public double? Kp;
    public DateTime KpTime;
    public DateTime Loaded = DateTime.MinValue;
    public string Status = "";

    public async Task LoadAsync(HttpClient http, CancellationToken ct)
    {
        var errs = new List<string>();
        double? ssn = null; string src = ""; DateTime when = default;
        try
        {
            var js = await Compat.ReadString((await http.GetAsync("https://prop.kc2g.com/api/essn.json?days=1", ct)).EnsureSuccessStatusCode().Content, ct);
            if (ParseKc2gEssn(js, out var v, out var t)) { ssn = v; when = t; src = "eSSN KC2G"; }
            else errs.Add("KC2G eSSN: ?");
        }
        catch (Exception ex) { errs.Add("KC2G eSSN: " + ex.Message); }
        if (ssn == null)
        {
            try
            {
                var js = await Compat.ReadString((await http.GetAsync("https://services.swpc.noaa.gov/json/solar-cycle/predicted-solar-cycle.json", ct)).EnsureSuccessStatusCode().Content, ct);
                if (ParseNoaaPredicted(js, DateTime.UtcNow, out var v)) { ssn = v; when = DateTime.UtcNow; src = "SSN NOAA"; }
            }
            catch (Exception ex) { errs.Add("NOAA SSN: " + ex.Message); }
        }
        double? kp = null; DateTime kpt = default;
        try
        {
            var js = await Compat.ReadString((await http.GetAsync("https://services.swpc.noaa.gov/products/noaa-planetary-k-index.json", ct)).EnsureSuccessStatusCode().Content, ct);
            if (ParseKp(js, out var v, out var t)) { kp = v; kpt = t; }
        }
        catch (Exception ex) { errs.Add("Kp: " + ex.Message); }
        if (ssn != null) { Ssn = ssn; SsnSource = src; SsnTime = when; FromKc2g = src == "eSSN KC2G"; }
        if (kp != null) { Kp = kp; KpTime = kpt; }
        Loaded = DateTime.UtcNow;
        Status = string.Join(" · ", errs);
    }

    static bool TryNum(JsonElement e, out double v)
    {
        v = 0;
        if (e.ValueKind == JsonValueKind.Number) { v = e.GetDouble(); return true; }
        if (e.ValueKind == JsonValueKind.String) return double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        return false;
    }

    static DateTime ToTime(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number)
        {
            double s = e.GetDouble();
            if (s > 1e11) s /= 1000;   // millisecondi
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(s);
        }
        if (e.ValueKind == JsonValueKind.String &&
            DateTime.TryParse(e.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)) return d;
        return DateTime.MinValue;
    }

    /// <summary>
    /// eSSN di prop.kc2g.com: si cercano gli oggetti con un campo "ssn" (preferendo la serie "24h") e si prende il più recente.
    /// </summary>
    public static bool ParseKc2gEssn(string json, out double ssn, out DateTime when)
    {
        ssn = 0; when = DateTime.MinValue;
        using var doc = JsonDocument.Parse(json);
        var found = new List<(double, DateTime, int)>();
        void Walk(JsonElement e, int pri)
        {
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("ssn", out var s) && TryNum(s, out var v))
                {
                    var t = DateTime.MinValue;
                    foreach (var k in new[] { "ts", "time", "timestamp", "date" })
                        if (e.TryGetProperty(k, out var tt)) { t = ToTime(tt); break; }
                    found.Add((v, t, pri));
                }
                foreach (var p in e.EnumerateObject()) Walk(p.Value, p.Name.Contains("24") ? 2 : pri);
            }
            else if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Walk(x, pri);
        }
        Walk(doc.RootElement, 1);
        if (found.Count == 0) return false;
        int best = found.Max(f => f.Item3);
        var pick = found.Where(f => f.Item3 == best).OrderBy(f => f.Item2).Last();
        ssn = pick.Item1; when = pick.Item2;
        return ssn >= 0 && ssn < 500;
    }

    /// <summary>SSN mensile previsto (NOAA SWPC): voce "time-tag" = "AAAA-MM", campo "predicted_ssn".</summary>
    public static bool ParseNoaaPredicted(string json, DateTime now, out double ssn)
    {
        ssn = 0;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return false;
        string key = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        foreach (var e in doc.RootElement.EnumerateArray())
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("time-tag", out var t) && t.GetString() == key &&
                e.TryGetProperty("predicted_ssn", out var v) && TryNum(v, out ssn)) return true;
        return false;
    }

    /// <summary>Kp planetario del NOAA: righe [tempo, Kp, ...] con intestazione, oppure oggetti con "Kp"/"kp_index".</summary>
    public static bool ParseKp(string json, out double kp, out DateTime when)
    {
        kp = 0; when = DateTime.MinValue;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return false;
        bool ok = false;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2 && TryNum(e[1], out var v)) { kp = v; when = ToTime(e[0]); ok = true; }
            else if (e.ValueKind == JsonValueKind.Object)
            {
                foreach (var k in new[] { "Kp", "kp", "kp_index", "estimated_kp" })
                    if (e.TryGetProperty(k, out var x) && TryNum(x, out var v2))
                    {
                        kp = v2; ok = true;
                        if (e.TryGetProperty("time_tag", out var tt)) when = ToTime(tt);
                        break;
                    }
            }
        }
        return ok;
    }
}

public sealed class PropCell
{
    public double Rel, Snr, Snr10, Snr90, MufDay, Elev, Corr, MyGain;
    public string ModeName = "";
    public bool Valid;
}

/// <summary>Uno spot confrontato con la previsione.</summary>
public sealed class CheckedSpot
{
    public SpotItem Spot;
    /// <summary>SNR previsto sullo stesso percorso, in 2500 Hz.</summary>
    public double Pred;
    /// <summary>Il suo SNR entra nella correzione (modi WSJT); gli altri contano solo come banda aperta.</summary>
    public bool Used;
}

/// <summary>Confronto per banda tra la previsione e gli spot dell'ultima ora.</summary>
public sealed class BandCheck
{
    /// <summary>Gli spot confrontati, dal più recente.</summary>
    public readonly List<CheckedSpot> Items = new List<CheckedSpot>();
    public string Band = "";
    public int Spots, WithSnr, HeardWhenClosed;
    /// <summary>Spot su percorsi che il modello dava aperti (affidabilità almeno 50%).</summary>
    public int PredOpen;
    /// <summary>Somma degli scarti assoluti (ascoltato - previsto) degli spot con SNR, per lo scarto medio.</summary>
    public double SumAbs;
    public double MeanAbs => WithSnr > 0 ? SumAbs / WithSnr : 0;
    public double Delta;        // ascoltato - previsto, dB, media pesata
    public double Corr;         // correzione applicata (Delta ridotto verso zero)
}

/// <summary>
/// Registro della verifica della previsione (Dati/verifica-previsione.csv): una riga per banda e per ora UTC con quanti spot
/// dell'ultima ora il modello dava aperti e lo scarto fra SNR ascoltato e previsto. Serve a tarare la correzione con gli spot.
/// </summary>
public static class PropVerifyLog
{
    static string _last = "";
    static readonly object Lock = new object();

    public static void Write(Dictionary<string, BandCheck> checks, DateTime nowUtc, string myCall)
    {
        if (checks == null || !checks.Values.Any(c => c.Spots > 0)) return;   // un'ora ancora senza spot non si segna: si scrive quando arrivano
        string hour = nowUtc.ToString("yyyy-MM-dd HH", CultureInfo.InvariantCulture);
        lock (Lock)
        {
            if (hour == _last) return;
            _last = hour;
            try
            {
                var path = Path.Combine(Settings.DataDir, "verifica-previsione.csv");
                bool head = !File.Exists(path);
                var sb = new System.Text.StringBuilder();
                if (head) sb.AppendLine("ora_utc;nominativo;banda;spot;con_snr;previsti_aperti;dati_chiusi;scarto_medio_db;scarto_assoluto_medio_db;correzione_db");
                foreach (var c in checks.Values.Where(c => c.Spots > 0))
                    sb.AppendLine(string.Join(";", hour + ":00", myCall, c.Band, c.Spots, c.WithSnr, c.PredOpen, c.HeardWhenClosed,
                        c.Delta.ToString("0.0", CultureInfo.InvariantCulture), c.MeanAbs.ToString("0.0", CultureInfo.InvariantCulture), c.Corr.ToString("0.0", CultureInfo.InvariantCulture)));
                File.AppendAllText(path, sb.ToString());
            }
            catch { }
        }
    }
}

public sealed class PropTable
{
    public static readonly string[] BandNames = { "160m", "80m", "60m", "40m", "30m", "20m", "17m", "15m", "12m", "10m" };
    public static readonly double[] BandMHz = { 1.84, 3.573, 5.357, 7.074, 10.136, 14.074, 18.1, 21.074, 24.915, 28.074 };

    /// <summary>Via lunga dello stesso collegamento, quando si confrontano le due vie; altrimenti null.</summary>
    public PropTable Alt;
    public string Call = "";
    public LatLon From, To;
    public bool LongPath, Reverse;
    public int Month;
    public double Ssn;
    public string SsnSource = "";
    public double? Kp;
    public double DistKm, Az;
    public string AntName = "";
    /// <summary>Terreno vero: orizzonte verso la stazione per banda (null se il terreno non c'e', NaN per le bande senza).</summary>
    public double[] TerrainHorizon;
    /// <summary>Quanto l'orizzonte toglie adesso al segnale, per banda (dB, NaN = non calcolato).</summary>
    public double[] HillLoss;
    /// <summary>Primo lobo della mia antenna verso la stazione, per banda (null per l'isotropa, NaN dove non si calcola).</summary>
    public double[] TerrainLobeEl, TerrainLobeGain;
    /// <summary>La mia antenna come l'ha usata il motore (per l'esportazione del file d'antenna).</summary>
    public IVoaAntenna MyAnt;
    public double TerrainBase = double.NaN;
    public PropSettings Set;
    public readonly PropCell[,] Cells = new PropCell[24, BandMHz.Length];
    public readonly double[] Muf = new double[24];
    public readonly double[] MaxMagLat = new double[24];
    /// <summary>Strato Es, ora per ora: foEs nel punto più debole del percorso, MUF Es, probabilità che l'Es porti i 10 e i 6 m (NaN oltre tre salti).</summary>
    public static readonly string[] EsBandNames = { "10m", "6m" };
    public static readonly double[] EsBandMHz = { 28.074, 50.313 };
    public readonly double[] EsFo = new double[24], EsMuf = new double[24];
    public readonly double[,] EsProb = new double[24, 2];
    public int EsHops, EsStations;
    public Dictionary<string, BandCheck> Checks = new Dictionary<string, BandCheck>();
    public DateTime Computed;
    public string Error = "";

    /// <summary>Indice della banda migliore per l'ora (REL più alta; a parità l'SNR), -1 se nessuna supera il 10%.</summary>
    public int Best(int hour)
    {
        if (Alt != null) return BestOfTwo(hour);
        int b = -1;
        for (int i = 0; i < BandMHz.Length; i++)
        {
            var c = Cells[hour, i];
            if (c == null || !c.Valid || c.Rel < 0.1) continue;
            if (b < 0 || c.Rel > Cells[hour, b].Rel + 0.02 || Math.Abs(c.Rel - Cells[hour, b].Rel) <= 0.02 && c.Snr > Cells[hour, b].Snr) b = i;
        }
        return b;
    }

    /// <summary>Conviene la via lunga in questa casella? (Solo con il confronto; sotto il 10% nessuna delle due.)</summary>
    public bool LongWins(int hour, int band) => Alt != null && Alt.Cells[hour, band] is PropCell l && l.Valid && l.Rel >= 0.1 && PropForecast.Better(l, Cells[hour, band]);

    /// <summary>La casella da mostrare: con il confronto, quella della via più favorevole.</summary>
    public PropCell Shown(int hour, int band) => LongWins(hour, band) ? Alt.Cells[hour, band] : Cells[hour, band];

    int BestOfTwo(int hour)
    {
        int b = -1;
        for (int i = 0; i < BandMHz.Length; i++)
        {
            var c = Shown(hour, i);
            if (c == null || !c.Valid || c.Rel < 0.1) continue;
            if (b < 0 || PropForecast.Better(c, Shown(hour, b))) b = i;
        }
        return b;
    }
}

public static class PropForecast
{
    /// <summary>Fra due caselle, la più favorevole: affidabilità più alta, a parità (2%) l'SNR.</summary>
    public static bool Better(PropCell a, PropCell than)
    {
        if (a == null || !a.Valid) return false;
        if (than == null || !than.Valid) return true;
        return a.Rel > than.Rel + 0.02 || Math.Abs(a.Rel - than.Rel) <= 0.02 && a.Snr > than.Snr;
    }

    /// <summary>10·log10(2500): da SNR in 1 Hz (VOACAP) a SNR in 2500 Hz (WSJT-X).</summary>
    public const double Bw2500 = 33.98;

    static VoaAntennaFile _ant;
    static string _antKey = "";

    public static VoaAntennaFile Antenna(PropSettings s, out string err)
    {
        err = "";
        if (string.IsNullOrWhiteSpace(s.AntFile)) return null;
        string key = s.AntFile + "|" + (File.Exists(s.AntFile) ? File.GetLastWriteTimeUtc(s.AntFile).Ticks : 0);
        try
        {
            if (key != _antKey) { _ant = VoaAntennaFile.Load(s.AntFile); _antKey = key; }
            return _ant.With(s.AntRotating, s.AntBearing);   // una copia: le bande possono avere direzioni diverse
        }
        catch (Exception ex) { err = ex.Message; _antKey = ""; _ant = null; return null; }
    }

    static readonly Dictionary<string, TerrainAntenna> _terr = new Dictionary<string, TerrainAntenna>();

    /// <summary>Posizione dell'antenna per il terreno: il locatore preciso se c'e', altrimenti quello della stazione.</summary>
    public static LatLon TerrainPos(PropSettings s, LatLon home) =>
        Locator.TryToLatLon((s.TerrainLoc ?? "").Trim(), out var p) ? p : home;

    /// <summary>Antenna sul terreno vero; le mattonelle Copernicus devono essere gia' caricate (Glo30.PrepareAsync).</summary>
    public static TerrainAntenna Terrain(PropSettings s, LatLon home, int model, double heightM, double stepDeg = 2)
    {
        var pos = TerrainPos(s, home);
        string key = string.Join("|", pos, HorizonData.Cached(pos, s.TerrainSite) != null, s.TerrainSite, model, heightM.ToString(CultureInfo.InvariantCulture), s.Ground, s.AntRotating, s.AntBearing.ToString(CultureInfo.InvariantCulture),
                                 stepDeg.ToString(CultureInfo.InvariantCulture));
        lock (_terr)
        {
            if (!_terr.TryGetValue(key, out var a))
            {
                if (_terr.Count > 40) _terr.Clear();
                a = new TerrainAntenna(az => TerrainProfile.Site(pos, az, s.TerrainSite), model, heightM, s.Ground, s.AntRotating, s.AntBearing, stepDeg);
                _terr[key] = a;
            }
            return a;
        }
    }

    static readonly Dictionary<string, NecAntenna> _necs = new Dictionary<string, NecAntenna>();

    /// <summary>I lobi importati da YA-NEC; null se non ce n'è nessuno.</summary>
    static NecAntenna Nec(PropSettings s, LatLon home, double stepDeg)
    {
        if (NecLobes.All.Count == 0) return null;
        var pos = TerrainPos(s, home);
        string key = string.Join("|", NecLobes.Version, s.NecName, s.Terrain, pos, HorizonData.Cached(pos, s.TerrainSite) != null, s.TerrainSite, s.Ground, stepDeg, s.AntRotating, s.AntBearing, s.AntHeight);
        lock (_models)
        {
            if (!_necs.TryGetValue(key, out var nec))
            {
                double site = s.TerrainSite;
                if (_necs.Count > 20) _necs.Clear();
                nec = new NecAntenna(NecLobes.Of(s.NecName), s.Terrain ? az => TerrainProfile.Site(pos, az, site) : (Func<double, TerrainProfile>)null, s.Ground, stepDeg, s.AntRotating, s.AntBearing, s.AntHeight);
                _necs[key] = nec;
            }
            return nec;
        }
    }

    static readonly Dictionary<string, ModelAntenna> _models = new Dictionary<string, ModelAntenna>();

    static ModelAntenna Model(PropSettings s, int model, double heightM)
    {
        string key = string.Join("|", model, heightM.ToString(CultureInfo.InvariantCulture), s.Ground, s.AntRotating, s.AntBearing.ToString(CultureInfo.InvariantCulture));
        lock (_models)
        {
            if (!_models.TryGetValue(key, out var a))
            {
                if (_models.Count > 60) _models.Clear();
                a = new ModelAntenna(model, heightM, s.Ground) { Rotating = s.AntRotating, BearingDeg = s.AntBearing };
                _models[key] = a;
            }
            return a;
        }
    }

    /// <summary>
    /// La mia antenna per il motore: isotropa, file VOACAP, antenna pronta sul suolo piatto o (se orizzontale e col terreno acceso)
    /// sul terreno vero; con le antenne per banda, una per banda. Restituisce null per l'isotropa.
    /// </summary>
    public static IVoaAntenna MyAntenna(PropSettings s, LatLon home, double stepDeg, out string name)
    {
        string fileErr = "";
        bool behind = false;
        // col terreno acceso l'orizzonte vale per tutte le antenne, anche per quelle che non hanno il calcolo del lobo sul terreno
        var hz = s.Terrain ? HorizonData.Cached(TerrainPos(s, home), s.TerrainSite) : null;
        IVoaAntenna Behind(IVoaAntenna a, double h) { if (hz == null) return a; behind = true; return new HorizonAntenna(a, hz, h); }
        IVoaAntenna One(PropSettings s, int m, double h)   // s = con la direzione della banda
        {
            if (m == AntModels.File) { var f = Antenna(s, out var e); if (f == null && e != "") fileErr = e; return Behind(f, h); }
            if (m == AntModels.VoaLib)
            {
                var a = VoaLibrary.Find(s.VoaLibName);
                if (a == null) { fileErr = L.T("antenna di VOACAP non scelta"); return null; }
                return Behind(new VoaLibUse(a) { Rotating = s.AntRotating, BearingDeg = s.AntBearing }, h);
            }
            if (m == AntModels.Nec) { var n = Nec(s, home, stepDeg); if (n == null) fileErr = L.T("nessun lobo di YA-NEC importato"); if (n != null) n.NoLobe = Behind(null, h); return n ?? Behind(null, h); }
            if (!AntModels.IsModel(m)) return Behind(null, h);
            if (s.Terrain) return Terrain(s, home, m, h, stepDeg);
            return Model(s, m, h);
        }
        string Desc(int m, double h)
        {
            if (m == AntModels.File)
            {
                var f = Antenna(s, out var e);
                return f != null ? (f.Description != "" ? f.Description : Path.GetFileName(s.AntFile)) : e != "" ? "⚠ " + e : L.T("isotropa (0 dBi)");
            }
            if (m == AntModels.VoaLib)
            {
                var a = VoaLibrary.Find(s.VoaLibName);
                return a == null ? L.T("antenna di VOACAP") : "VOACAP " + a.Name + " (" + a.Description + ")";
            }
            return m == AntModels.Nec && s.NecName != "" ? s.NecName : AntModels.Describe(m, h);
        }
        string tail = "";
        bool anyModel = false, anyTerr = false, anyFlat = false;
        void Note(int m) { if (!AntModels.IsModel(m)) return; anyModel = true; if (s.Terrain) anyTerr = true; else anyFlat = true; }
        IVoaAntenna res;
        if (!s.PerBand)
        {
            res = One(s, s.AntModel, s.AntHeight);
            name = Desc(s.AntModel, s.AntHeight);
            Note(s.AntModel);
        }
        else
        {
            int nb = PropTable.BandMHz.Length;
            var arr = new IVoaAntenna[nb];
            var parts = new List<string>();
            int start = 0;
            for (int b = 0; b < nb; b++)
            {
                var (m, h) = s.BandAnt(b);
                arr[b] = One(s.ForBand(b), m, h);
                Note(m);
                bool last = b == nb - 1 || s.BandAnt(b + 1) != (m, h) || s.BandDir(b + 1) != s.BandDir(b);
                if (!last) continue;
                string bands = start == b ? PropTable.BandNames[b] : PropTable.BandNames[start].Replace("m", "") + "-" + PropTable.BandNames[b];
                var (rot, az) = s.BandDir(b);
                parts.Add(bands + " " + Desc(m, h) + (s.BandDirChoice(b) == 0 ? "" : rot ? " (" + L.T("rotativa") + ")" : " (" + L.F("fissa a {0:0}°", az) + ")"));
                start = b + 1;
            }
            res = arr.All(x => x == null) ? null : new BandAntenna(arr);
            name = string.Join(", ", parts);
        }
        if (anyTerr) tail += " " + L.T("sul terreno vero (HFTA, Copernicus GLO-30)");
        if (anyFlat) tail += " " + L.F("su {0}", L.T(AntModels.GroundNames[s.Ground]).ToLowerInvariant());
        if (anyModel) name += tail;
        else if (behind) name += " " + L.T("dietro l'orizzonte vero (Copernicus)");
        if (fileErr != "" && !name.Contains("⚠")) name += " ⚠ " + fileErr;
        return res;
    }

    internal static VoacapEngine Engine(PropSettings s, LatLon home, double ssn, int month, IVoaAntenna ant, bool myAntOnTx)
    {
        var e = new VoacapEngine();
        e.Pm.Ssn = Math.Max(0, Math.Min(300, ssn));
        e.Pm.Month = month;
        e.Pm.TxPower = s.PowerW;
        e.Pm.MinAngle = s.MinAngleDeg * V.RinD;
        e.Pm.ManMadeNoiseAt3MHz = PropSettings.NoiseValues[s.Noise];
        e.Pm.RequiredSnr = s.ReqSnr + Bw2500;
        e.Pm.RequiredReliability = 0.9;
        if (ant != null)
        {
            var farm = myAntOnTx ? e.TxAnts : e.RxAnts;
            farm.Ants.Add((0, 1000, ant));
            farm.Hill = Hill(s, home);
        }
        return e;
    }

    static Func<double, double, double, double> _hill; static string _hillKey = "";

    /// <summary>Perdita dell'orizzonte per frequenza, elevazione e azimut, all'altezza dell'antenna di ogni banda; null col terreno spento.</summary>
    static Func<double, double, double, double> Hill(PropSettings s, LatLon home)
    {
        var pos = TerrainPos(s, home);
        var hz = s.Terrain ? HorizonData.Cached(pos, s.TerrainSite) : null;
        if (hz == null) return null;
        var hs = Enumerable.Range(0, PropTable.BandMHz.Length).Select(b => MyHeight(s, b)).ToArray();
        string key = pos + "|" + s.TerrainSite.ToString(CultureInfo.InvariantCulture) + "|" + string.Join("|", hs.Select(h => h.ToString(CultureInfo.InvariantCulture)));
        lock (_models)
        {
            if (key != _hillKey)
            {
                var a = new BandAntenna(hs.Select(h => (IVoaAntenna)new HorizonAntenna(null, hz, h)).ToArray());
                _hill = (f, el, az) => -a.GainDb(f, el, az); _hillKey = key;
            }
            return _hill;
        }
    }

    /// <summary>Altezza sul suolo dell'antenna della banda: per i lobi di YA-NEC è quella del modello.</summary>
    public static double MyHeight(PropSettings s, int b)
    {
        var (m, h) = s.BandAnt(b);
        var n = m == AntModels.Nec ? NecLobes.Of(s.NecName).FirstOrDefault(x => x.Band == b) : null;
        return Math.Max(0.5, n != null && (n.Full == null || n.Full.OnGround) ? n.HeightM : h);
    }

    internal static PropCell Cell(VoacapEngine e, Prediction p, bool myTx) => new PropCell
    {
        MyGain = myTx ? p.Sig.TxGain_dB : p.Sig.RxGain_dB,
        Valid = p.Sig.Snr10 > 0 || p.Sig.Reliability > 0,
        Rel = p.Sig.Reliability,
        Snr = p.Sig.Snr_dB - Bw2500,
        Snr10 = p.Sig.Snr10, Snr90 = p.Sig.Snr90,
        MufDay = p.Sig.MufDay,
        Elev = p.TxElevation * V.DinR,
        ModeName = e.GetModeName(p),
    };

    /// <summary>Affidabilità ricalcolata dopo aver spostato l'SNR mediano di "corr" dB (stessa formula di VOACAP).</summary>
    public static double RelWith(PropCell c, double corr, double reqSnr)
    {
        double snr = c.Snr + corr;
        double z = reqSnr - snr;
        double sd = (z <= 0 ? c.Snr10 : c.Snr90) / V.NORM_DECILE;
        if (sd <= 0) return z <= 0 ? 1 : 0;
        return 1 - V.CumulativeNormal(z / sd);
    }

    public static PropTable Compute(LatLon home, LatLon other, string call, PropSettings s, double ssn, string ssnSource, double? kp,
                                    DateTime nowUtc, IEnumerable<SpotItem> spots, List<EsObs> esObs = null, SpotField field = null)
    {
        if (s.Compare)
        {
            // le due vie insieme: la corta è la tabella principale, la lunga sta in Alt con la stessa correzione degli spot
            var sp = s.Clone(); sp.Compare = false; sp.LongPath = false;
            var lp = s.Clone(); lp.Compare = false; lp.LongPath = true;
            var res = Compute(home, other, call, sp, ssn, ssnSource, kp, nowUtc, spots, esObs, field);
            res.Alt = Compute(home, other, call, lp, ssn, ssnSource, kp, nowUtc, spots, esObs, field, res.Checks);
            return res;
        }
        return Compute(home, other, call, s, ssn, ssnSource, kp, nowUtc, spots, esObs, field, null);
    }

    static PropTable Compute(LatLon home, LatLon other, string call, PropSettings s, double ssn, string ssnSource, double? kp,
                             DateTime nowUtc, IEnumerable<SpotItem> spots, List<EsObs> esObs, SpotField field, Dictionary<string, BandCheck> ready)
    {
        var t = new PropTable
        {
            Call = call, LongPath = s.LongPath, Reverse = s.Reverse, Month = nowUtc.Month, Ssn = ssn, SsnSource = ssnSource, Kp = kp, Set = s.Clone(),
            From = s.Reverse ? other : home, To = s.Reverse ? home : other, Computed = nowUtc,
        };
        t.DistKm = Geo.DistKm(home, other);
        t.Az = Geo.Azimuth(home, other);
        if (s.LongPath) { t.DistKm = 2 * Math.PI * Geo.EarthKm - t.DistKm; t.Az = (t.Az + 180) % 360; }
        var ant = MyAntenna(s, home, 2, out var antName);
        t.AntName = antName;
        t.MyAnt = ant;
        if (ant != null)
        {
            var tp = TerrainPos(s, home);
            double az = Geo.Azimuth(tp, other);
            if (s.LongPath) az = (az + 180) % 360;
            int nb = PropTable.BandMHz.Length;
            t.TerrainLobeEl = new double[nb]; t.TerrainLobeGain = new double[nb];
            var hor = new double[nb];
            bool terr = false;
            for (int b = 0; b < nb; b++)
            {
                t.TerrainLobeEl[b] = t.TerrainLobeGain[b] = hor[b] = double.NaN;
                var a = ant is BandAntenna ba ? ba.Bands[b] : ant;
                if (a is TerrainAntenna ta)
                {
                    var r = ta.Pattern(PropTable.BandMHz[b], az);
                    if (r == null) continue;
                    terr = true;
                    hor[b] = r.Horizon; t.TerrainLobeEl[b] = r.FirstLobeEl; t.TerrainLobeGain[b] = r.FirstLobeGain;
                }
                else if (a is ModelAntenna ma)
                {
                    var (el, g) = ma.FirstLobe(PropTable.BandMHz[b], az * Math.PI / 180);
                    t.TerrainLobeEl[b] = el; t.TerrainLobeGain[b] = g;
                }
                else if (a is NecAntenna na && na.Pattern(PropTable.BandMHz[b], az) is double[] pat)
                {
                    var (el, g) = NecAntenna.FirstLobe(pat);
                    t.TerrainLobeEl[b] = el; t.TerrainLobeGain[b] = g;
                }
            }
            var hzn = s.Terrain ? HorizonData.Cached(tp, s.TerrainSite) : null;
            if (hzn != null) for (int b = 0; b < nb; b++) if (double.IsNaN(hor[b])) { hor[b] = hzn.At(az, Math.Max(0.5, s.BandAnt(b).Height)).Angle; terr = true; }
            if (terr)
            {
                t.TerrainHorizon = hor;
                t.TerrainBase = TerrainProfile.Sample(tp, az, 100, 20, s.TerrainSite).BaseHeight;
            }
        }
        var e = Engine(s, home, ssn, t.Month, ant, !s.Reverse);
        e.Pm.LongPath = s.LongPath;
        for (int h = 0; h < 24; h++)
        {
            e.Pm.TxLoc = GeoPoint.FromDeg(t.From.Lat, t.From.Lon);
            e.RxLoc = GeoPoint.FromDeg(t.To.Lat, t.To.Lon);
            e.UtcTime = h / 24.0;
            var fr = PropTable.BandMHz.Concat(new[] { 0.0 }).ToArray();
            e.Freqs = fr;
            e.Predict();
            for (int b = 0; b < PropTable.BandMHz.Length; b++) t.Cells[h, b] = Cell(e, e.Results[b], !s.Reverse);
            t.Muf[h] = e.MufCalc.Muf;
            t.MaxMagLat[h] = e.ControlPoints.Max(c => Math.Abs(c.MagLat)) * V.DinR;
        }
        if ((s.Reverse ? e.RxAnts : e.TxAnts).Hill != null)
        {
            var farm = s.Reverse ? e.RxAnts : e.TxAnts;
            farm.IgnoreHill = true;
            e.Pm.TxLoc = GeoPoint.FromDeg(t.From.Lat, t.From.Lon); e.RxLoc = GeoPoint.FromDeg(t.To.Lat, t.To.Lon);
            e.UtcTime = nowUtc.Hour / 24.0; e.Freqs = PropTable.BandMHz.ToArray();
            e.Predict();
            t.HillLoss = new double[PropTable.BandMHz.Length];
            for (int b = 0; b < t.HillLoss.Length; b++) t.HillLoss[b] = Math.Max(0, Cell(e, e.Results[b], !s.Reverse).Snr - t.Cells[nowUtc.Hour, b].Snr);
        }
        // strato Es (solo via corta: per la via lunga i salti sarebbero troppi)
        t.EsStations = esObs?.Count ?? 0;
        for (int h = 0; h < 24; h++)
        {
            int dh = Math.Abs(h - nowUtc.Hour); dh = Math.Min(dh, 24 - dh);
            var es = new EsModel(t.Month, ssn, h, esObs, dh);
            var r = s.LongPath ? new EsPath { Muf = double.NaN, Fo = double.NaN } : es.Path(home, other);
            t.EsFo[h] = r.Fo; t.EsMuf[h] = r.Muf; t.EsHops = r.Hops;
            for (int b = 0; b < PropTable.EsBandMHz.Length; b++) t.EsProb[h, b] = r.Hops == 0 ? double.NaN : es.Probability(home, other, PropTable.EsBandMHz[b]);
        }
        if (s.Nowcast && spots != null)
        {
            t.Checks = ready ?? Nowcast(home, s, ssn, nowUtc, spots, MyAntenna(s, home, 10, out _));
            int nowH = nowUtc.Hour;
            for (int h = 0; h < 24; h++)
            {
                int dh = Math.Abs(h - nowH); dh = Math.Min(dh, 24 - dh);
                double decay = Math.Exp(-dh / 2.0);   // la correzione vale per le ore vicine all'adesso
                for (int b = 0; b < PropTable.BandMHz.Length; b++)
                {
                    double own = t.Checks.TryGetValue(PropTable.BandNames[b], out var c) && c.WithSnr > 0 ? c.Corr : 0;
                    if (field != null && !s.LongPath) own = field.Total(b, CoverageHour.CellOf(other), own, t.Cells[h, b].Snr);   // come sulla mappa
                    if (own != 0)
                    {
                        var cell = t.Cells[h, b];
                        cell.Corr = own * decay;
                        cell.Rel = RelWith(cell, cell.Corr, s.ReqSnr);
                        cell.Snr += cell.Corr;
                    }
                }
            }
        }
        return t;
    }

    static bool WsjtMode(string m)
    {
        m = (m ?? "").ToUpperInvariant();
        return m == "FT8" || m == "FT4" || m.StartsWith("JT") || m == "Q65" || m == "FST4" || m == "MSK144" || m == "WSPR";
    }

    /// <summary>
    /// Spot dell'ultima ora contro la previsione per lo stesso percorso: chi mi sente (io trasmetto) e chi sento io (io ricevo).
    /// Gli SNR confrontabili sono quelli dei modi WSJT (2500 Hz); la potenza dell'altra stazione si suppone uguale alla mia.
    /// Peso degli spot: e^(-età/30 min); ogni differenza è limitata a ±20 dB. La correzione è la media pesata ridotta verso
    /// zero (come se ci fossero altri 3 spot in accordo col modello) e limitata a ±10 dB.
    /// </summary>
    public static Dictionary<string, BandCheck> Nowcast(LatLon home, PropSettings s, double ssn, DateTime nowUtc, IEnumerable<SpotItem> spots, IVoaAntenna ant)
    {
        var res = PropTable.BandNames.ToDictionary(b => b, b => new BandCheck { Band = b });
        var list = spots.Where(x => x.HasPos && !x.PosApprox && (nowUtc - x.Time).TotalMinutes <= 60 && res.ContainsKey(x.Band))
                        .OrderByDescending(x => x.Time).Take(400).ToList();
        if (list.Count == 0) return res;
        var engTx = Engine(s, home, ssn, nowUtc.Month, ant, true);
        var engRx = Engine(s, home, ssn, nowUtc.Month, ant, false);
        var cache = new Dictionary<string, PropCell>();
        var sumW = new Dictionary<string, double>();
        var sumWD = new Dictionary<string, double>();
        foreach (var sp in list)
        {
            var bc = res[sp.Band];
            bc.Spots++;
            int bi = Array.IndexOf(PropTable.BandNames, sp.Band);
            bool iTx = sp.Dir == SpotDir.HeardMe;
            double hour = sp.Time.Hour + sp.Time.Minute / 60.0;
            string key = $"{bi}|{iTx}|{Math.Round(sp.Pos.Lat)}|{Math.Round(sp.Pos.Lon)}|{(int)Math.Round(hour)}";
            if (!cache.TryGetValue(key, out var cell))
            {
                var e = iTx ? engTx : engRx;
                var a = iTx ? home : sp.Pos;
                var b = iTx ? sp.Pos : home;
                e.Pm.LongPath = false;
                e.Pm.TxLoc = GeoPoint.FromDeg(a.Lat, a.Lon);
                e.RxLoc = GeoPoint.FromDeg(b.Lat, b.Lon);
                e.UtcTime = Math.Round(hour) / 24.0;
                e.Freqs = new[] { PropTable.BandMHz[bi] };
                try { e.Predict(); cell = Cell(e, e.Results[0], iTx); } catch { cell = null; }
                cache[key] = cell;
            }
            if (cell == null) continue;
            bc.Items.Add(new CheckedSpot { Spot = sp, Pred = cell.Snr, Used = sp.Snr.HasValue && WsjtMode(sp.Mode) });
            if (cell.Rel < 0.1) bc.HeardWhenClosed++;
            if (cell.Rel >= 0.5) bc.PredOpen++;
            if (!sp.Snr.HasValue || !WsjtMode(sp.Mode)) continue;
            double w = Math.Exp(-(nowUtc - sp.Time).TotalMinutes / 30);
            double d = Math.Max(-20, Math.Min(20, sp.Snr.Value - cell.Snr));   // uno spot "impossibile" non deve pesare troppo
            bc.WithSnr++;
            bc.SumAbs += Math.Abs(sp.Snr.Value - cell.Snr);
            sumW[sp.Band] = (sumW.TryGetValue(sp.Band, out var x1) ? x1 : 0) + w;
            sumWD[sp.Band] = (sumWD.TryGetValue(sp.Band, out var x2) ? x2 : 0) + w * d;
        }
        foreach (var bc in res.Values)
            if (sumW.TryGetValue(bc.Band, out var w) && w > 0)
            {
                bc.Delta = sumWD[bc.Band] / w;
                bc.Corr = Math.Max(-10, Math.Min(10, sumWD[bc.Band] / (w + 3)));
            }
        return res;
    }
}

/// <summary>
/// File d'ingresso di VOACAP (voacapx.dat) con gli stessi dati della tabella, per far girare la stessa previsione in voacapl
/// (Linux) o in VOACAP per Windows e confrontarla. Schede a colonne fisse come in VOACAP (vedi l'intestazione di voacapx.out).
/// </summary>
public static class VoacapDeck
{
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    /// <summary>Campo Fortran fw.d (con il punto anche quando d = 0, come "145.").</summary>
    static string F(double v, int w, int dec)
    {
        var s = dec == 0 ? Math.Round(v).ToString("0", Ci) + "." : v.ToString("0." + new string('0', dec), Ci);
        if (s.Length > w && dec > 0) s = v.ToString("0." + new string('0', Math.Max(0, dec - 1)), Ci);
        if (s.Length > w) s = Math.Round(v).ToString("0", Ci) + ".";
        return s.Length >= w ? s.Substring(0, w) : s.PadLeft(w);
    }

    static string I(int v, int w) => v.ToString(Ci).PadLeft(w);
    static string Card(string name) => name.PadRight(10);
    static string Lab(string s) { s = (s ?? "").Replace("[", "").Replace("]", ""); return (s.Length > 20 ? s.Substring(0, 20) : s).PadRight(20); }

    /// <summary>Nome del file d'antenna che YA-PROP scrive accanto all'esportazione (da copiare in itshfbc/antennas/user).</summary>
    public const string AntFileOut = "ya-prop.ant";

    /// <summary>
    /// Nome del file d'antenna come lo vuole la scheda ANTENNA di voacapl (cartella itshfbc/antennas, "/" e minuscole,
    /// come nelle prove di voacapl): "default/isotrope" oppure "user/ya-prop.ant".
    /// </summary>
    public static string AntennaRef(PropTable t) => t.MyAnt == null ? "default/isotrope" : "user/" + AntFileOut;

    /// <summary>
    /// La mia antenna come file VOACAP di tipo 14 (30 frequenze da 1 a 30 MHz × 91 elevazioni), verso la stazione della tabella:
    /// comprende suolo, terreno vero, direzione fissa e antenne per banda. Formato (2x,f6.1,(t10,10f7.3)) come samples/sample.14
    /// di voacapl: numero della frequenza (i2), efficienza (0, f6.2) e i 91 guadagni dalla colonna 10.
    /// </summary>
    public static string BuildAntFile(PropTable t)
    {
        var sb = new System.Text.StringBuilder();
        void Line(string l) => sb.Append(l).Append("\r\n");
        Line(Trunc("YA-PROP: " + (t.AntName ?? "").Replace("⚠", ""), 78));
        Line(I(3, 5) + "    parameters");
        Line(F(0, 10, 3) + "  [ 1] Max Gain dBi..:");
        Line(F(14, 10, 3) + "  [ 2] Antenna Type..:");
        Line(F(0, 10, 3) + "  [ 3] Azimuth.......:");
        double az = t.Az * Math.PI / 180;
        for (int f = 1; f <= 30; f++)
        {
            var v = new List<double>();
            for (int e = 0; e <= 90; e++) v.Add(Math.Max(-99.9, Math.Min(99.9, t.MyAnt == null ? 0 : t.MyAnt.GainDb(f, e * Math.PI / 180, az))));
            for (int i = 0; i < v.Count; i += 10)
            {
                var row = new System.Text.StringBuilder(i == 0 ? I(f, 2) + F(0, 6, 2) + " " : new string(' ', 9));
                for (int j = i; j < Math.Min(v.Count, i + 10); j++) row.Append(F(v[j], 7, 3));
                Line(row.ToString());
            }
        }
        return sb.ToString();
    }

    static string Trunc(string s, int n) => s.Length > n ? s.Substring(0, n) : s;

    // CIRCUIT: (f5.2,a1, f9.2,a1) per il trasmettitore, (f9.2,a1, f9.2,a1) per il ricevitore
    static string Circuit(LatLon p, int latW) =>
        F(Math.Abs(p.Lat), latW, 2) + (p.Lat >= 0 ? "N" : "S") + F(Math.Abs(p.Lon), 9, 2) + (p.Lon >= 0 ? "E" : "W");

    public static string Build(PropTable t, string myCall)
    {
        var s = t.Set;
        var sb = new System.Text.StringBuilder();
        void Line(string l) => sb.Append(l).Append("\r\n");
        string me = string.IsNullOrEmpty(myCall) ? "YA-PROP" : myCall;
        string other = t.Call == "" ? Locator.FromLatLon(t.To.Lat, t.To.Lon) : t.Call;
        string txLab = t.Reverse ? other : me, rxLab = t.Reverse ? me : other;
        Line(Card("COMMENT") + "YA-PROP " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", Ci) + " UTC, SSN " + t.Ssn.ToString("0", Ci) + " (" + t.SsnSource + ")");
        Line(Card("LINEMAX") + I(55, 5) + "       number of lines-per-page");
        Line(Card("COEFFS") + "CCIR");
        Line(Card("TIME") + I(1, 5) + I(24, 5) + I(1, 5) + I(1, 5));
        Line(Card("MONTH") + I(t.Computed.Year, 5) + F(t.Month, 5, 2));
        Line(Card("SUNSPOT") + F(Math.Round(t.Ssn), 5, 0));
        Line(Card("LABEL") + Lab(txLab) + Lab(rxLab));
        Line(Card("CIRCUIT") + Circuit(t.From, 5) + Circuit(t.To, 9) + "  " + (t.LongPath ? "L" : "S") + I(0, 6));
        Line(Card("SYSTEM") + F(1, 5, 0) + F(PropSettings.NoiseValues[s.Noise], 5, 1) + F(s.MinAngleDeg, 5, 2) + F(90, 5, 0) +
             F(s.ReqSnr + PropForecast.Bw2500, 5, 1) + F(3, 5, 2) + F(0.1, 5, 2));
        Line(Card("FPROB") + F(1, 5, 2) + F(1, 5, 2) + F(1, 5, 2) + F(0, 5, 2));
        double kw = s.PowerW / 1000.0;
        string ant = AntennaRef(t);
        string txAnt = t.Reverse ? "default/isotrope" : ant, rxAnt = t.Reverse ? ant : "default/isotrope";
        double beam = s.AntRotating ? t.Az : s.AntBearing;
        double txBeam = t.Reverse ? 0 : beam, rxBeam = t.Reverse ? beam : 0;
        Line(Card("ANTENNA") + I(1, 5) + I(1, 5) + I(2, 5) + I(30, 5) + F(0, 10, 3) + "[" + txAnt.PadRight(21) + "]" + F(txBeam, 5, 1) + F(kw, 10, 4));
        Line(Card("ANTENNA") + I(2, 5) + I(2, 5) + I(2, 5) + I(30, 5) + F(0, 10, 3) + "[" + rxAnt.PadRight(21) + "]" + F(rxBeam, 5, 1) + F(0, 10, 4));
        var fr = new System.Text.StringBuilder();
        foreach (var f in PropTable.BandMHz) fr.Append(F(f, 5, 2));
        fr.Append(F(0, 5, 2));
        Line(Card("FREQUENCY") + fr);
        Line(Card("METHOD") + I(30, 5) + I(0, 5));
        Line("EXECUTE");
        Line("QUIT");
        return sb.ToString();
    }

    /// <summary>
    /// Lo stesso circuito nel formato ".voa" da punto a punto di VOACAP per Windows (come lo scrive 4nec2 per MAKEVOA):
    /// frequenze in kHz, antenne "CARTELLA\FILE" con la cartella su 8 caratteri.
    /// </summary>
    public static string BuildVoa(PropTable t, string myCall)
    {
        var s = t.Set;
        var sb = new System.Text.StringBuilder();
        void Line(string l) => sb.Append(l).Append("\r\n");
        string me = string.IsNullOrEmpty(myCall) ? "YA-PROP" : myCall;
        string other = t.Call == "" ? Locator.FromLatLon(t.To.Lat, t.To.Lon) : t.Call;
        string txLab = t.Reverse ? other : me, rxLab = t.Reverse ? me : other;
        string Pos(LatLon p) => F(Math.Abs(p.Lat), 5, 2) + (p.Lat >= 0 ? "N" : "S") + F(Math.Abs(p.Lon), 9, 2) + (p.Lon >= 0 ? "E" : "W");
        string AntW(bool mine)
        {
            if (!mine || t.MyAnt == null) return "DEFAULT \\ISOTROPE";
            return "USER    \\" + AntFileOut.ToUpperInvariant();
        }
        Line("Method   :   30=Short/Long smoothing                             ");
        var months = new System.Text.StringBuilder(I(t.Computed.Year, 5) + "=" + I(t.Month, 5));
        for (int i = 1; i < 12; i++) months.Append(I(0, 5));
        Line("Months   :" + months);
        var ssns = new System.Text.StringBuilder("      " + I((int)Math.Round(t.Ssn), 5));
        for (int i = 1; i < 12; i++) ssns.Append(I(0, 5));
        Line("Ssns     :" + ssns);
        Line("Hours    :" + I(1, 5) + I(24, 5) + I(1, 5) + " U=UT at Transmitter   ");
        Line("Transmit : " + Pos(t.From) + "   " + Lab(txLab));
        Line("Receive  : " + Pos(t.To) + "   " + Lab(rxLab) + " " + (t.LongPath ? "Long " : "Short"));
        var fr = new System.Text.StringBuilder();
        foreach (var f in PropTable.BandMHz) fr.Append(I((int)Math.Round(f * 1000), 6));
        fr.Append(I(0, 6));
        Line("Freqs    :" + fr);
        Line("System   :" + I((int)Math.Round(PropSettings.NoiseValues[s.Noise]), 5) + F(s.MinAngleDeg, 10, 3) + I(90, 5) +
             I((int)Math.Round(s.ReqSnr + PropForecast.Bw2500), 5) + F(3, 10, 3) + F(0.1, 10, 3));
        Line("Fprob    : 1.00 1.00 1.00 0.00");
        double beam = s.AntRotating ? t.Az : s.AntBearing;
        Line("Rec Ants :" + AntW(t.Reverse).PadRight(21) + F(0, 10, 2) + F(t.Reverse ? beam : 0, 10, 2));
        Line("Numants  :" + I(1, 5));
        Line("Xmtr Ants: 1=" + I(2, 3) + I(30, 3) + F(0, 7, 3) + " " + AntW(!t.Reverse).PadRight(21) + F(t.Reverse ? 0 : beam, 7, 1) +
             F(s.PowerW / 1000.0, 10, 5));
        return sb.ToString();
    }
}
