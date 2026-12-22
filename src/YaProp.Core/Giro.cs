// Ionosonde GIRO (Global Ionosphere Radio Observatory, UMass Lowell): foF2, MUF(3000), foEs e h'Es in diretta.
// Ripreso da E-LAYER ANALYZER (IC8TEM), Giro.cs. Servizio pubblico lgdc.uml.edu/fastchar/getbest: una riga per ionogramma,
// "ora CS valore QD valore QD …" nell'ordine delle caratteristiche chieste; "---" = mancante.
// Dati GIRO: licenza CC BY-NC-SA 4.0 (solo uso non commerciale), con la citazione di Reinisch e Galkin 2011.
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace YaProp.Core;

/// <summary>Un ionogramma: frequenze in MHz, h'Es in km; NaN = valore mancante.</summary>
public sealed class GiroRec { public DateTime Utc; public double Cs = double.NaN, FoF2 = double.NaN, Muf = double.NaN, FoEs = double.NaN, HEs = double.NaN; }

public sealed class GiroStation
{
    public string Code = "", Name = "", Error = "";
    public LatLon Pos;
    public readonly List<GiroRec> Recs = new List<GiroRec>();   // in ordine di tempo, ultime 48 ore

    public GiroRec Last { get { lock (Recs) return Recs.Count > 0 ? Recs[Recs.Count - 1] : null; } }
    public bool Fresh { get { var r = Last; return r != null && (DateTime.UtcNow - r.Utc).TotalMinutes <= Giro.FreshMin; } }
    public List<GiroRec> Snapshot() { lock (Recs) return Recs.ToList(); }
}

/// <summary>Le stazioni e le loro ultime 48 ore, tenute anche in Dati/giro (si chiedono solo i dati nuovi).</summary>
public sealed class Giro
{
    public const string Url = "https://lgdc.uml.edu/fastchar/getbest";
    /// <summary>Oltre 90 minuti dall'ultimo ionogramma la stazione è "vecchia" (grigia) e non corregge più la previsione.</summary>
    public const double FreshMin = 90;
    public const double HistoryHours = 48;

    public readonly List<GiroStation> Stations = List0.Select(s => new GiroStation { Code = s.Item1, Name = s.Item2, Pos = new LatLon(s.Item3, s.Item4) }).ToList();
    public DateTime Loaded = DateTime.MinValue;
    public int Version, FreshCount, Failed;
    public string Status = "";
    string _dir;
    int _busy;
    volatile bool _hes = true;

    // codice URSI, nome, latitudine, longitudine (est positiva): stazioni non dismesse dell'elenco ULCAR
    static readonly (string, string, double, double)[] List0 =
    {
        ("THJ77", "Qaanaaq", 77.5, -69.4), ("TR169", "Tromsø", 69.6, 19.2), ("NO369", "Norilsk", 69.4, 88.1), ("SMJ67", "Sondrestrom", 67.0, -50.7),
        ("ZH466", "Zhigansk", 66.8, 123.4), ("CO764", "College (Alaska)", 64.9, -147.8), ("GA762", "Gakona (Alaska)", 62.24, -145.09),
        ("YA462", "Yakutsk", 62.0, 129.6), ("NQJ61", "Narsarsuaq", 61.2, -45.4), ("LE061", "Lerwick", 60.1, -1.2),
        ("KS759", "King Salmon (Alaska)", 58.7, -156.6), ("JR055", "Juliusruh", 54.6, 13.4), ("MH453", "Mohe", 53.5, 112.3),
        ("IR352", "Irkutsk", 52.4, 104.3), ("FF051", "Fairford", 51.7, -1.5), ("RL052", "Chilton", 51.5, -0.6), ("DB049", "Dourbes", 50.1, 4.6),
        ("PQ052", "Průhonice", 50.0, 14.6), ("SO148", "Sopron", 47.63, 16.72), ("AFJ49", "Argentia", 47.3, -54.0),
        ("MHJ45", "Millstone Hill", 42.6, -71.5), ("RO041", "Roma", 41.9, 12.5), ("EB040", "Roquetes (Ebro)", 40.8, 0.5),
        ("VT139", "San Vito dei Normanni", 40.6, 17.8), ("BP440", "Beijing", 40.3, 116.2), ("BC840", "Boulder", 40.0, -105.3),
        ("AT138", "Atene", 38.0, 23.5), ("GM037", "Gibilmanna", 37.9, 14.0), ("WP937", "Wallops Island", 37.9, -75.5),
        ("AN438", "Anyang", 37.39, 126.95), ("EA036", "El Arenosillo", 37.1, -6.7), ("SN437", "Osan", 37.1, 127.0),
        ("TO535", "Kokubunji", 35.7, 139.5), ("PA836", "Point Arguello", 34.7, -120.6), ("IS233", "Islamabad", 33.8, 72.9),
        ("DS932", "Dyess", 32.5, -99.7), ("BJJ32", "Bermuda", 32.4, -64.7), ("EG931", "Eglin", 30.4, -86.8), ("OK426", "Okinawa", 26.3, 127.8),
        ("CL424", "Chung-Li", 25.0, 121.2), ("KA225", "Karachi", 25.0, 67.1), ("HA419", "Hainan", 19.4, 109.0),
        ("PRJ18", "Ramey (Porto Rico)", 18.5, -67.1), ("SA418", "Sanya", 18.3, 109.6), ("KJ609", "Kwajalein", 9.4, 167.4),
        ("BVJ03", "Boa Vista", 2.8, -60.7), ("SAA0K", "São Luís", -2.5, -44.2), ("FZA0M", "Fortaleza", -3.8, -38.0),
        ("AS00Q", "Ascensione", -8.0, -14.0), ("JI91J", "Jicamarca", -12.0, -76.8), ("DW41K", "Darwin", -12.5, 130.9),
        ("CGK21", "Campo Grande", -20.5, -54.7), ("LM42B", "Learmonth", -21.8, 114.0), ("MU12K", "Madimbo", -22.38, 30.88),
        ("CAJ2M", "Cachoeira Paulista", -22.7, -45.0), ("TUJ20", "Tucumán", -26.9, -65.4), ("LV12P", "Louisvale", -28.51, 21.24),
        ("GR13L", "Grahamstown", -33.3, 26.5), ("BV53Q", "Bundoora", -37.72, 145.05), ("PMJ4K", "Puerto Madryn", -42.7, -65.3),
        ("PSJ5J", "Port Stanley", -51.6, -57.9), ("ZS36R", "Zhongshan (Antartide)", -69.4, 76.4),
    };

    public void Init(string dataDir)
    {
        _dir = Path.Combine(dataDir, "giro");
        try { Directory.CreateDirectory(_dir); } catch { }
        foreach (var s in Stations) LoadCache(s);
        Count();
    }

    void Count() { FreshCount = Stations.Count(s => s.Fresh); Version++; }

    void LoadCache(GiroStation s)
    {
        try
        {
            var f = Path.Combine(_dir, s.Code + ".csv");
            if (!File.Exists(f)) return;
            var lim = DateTime.UtcNow.AddHours(-HistoryHours);
            var l = new List<GiroRec>();
            foreach (var line in File.ReadAllLines(f))
            {
                var p = line.Split(';');
                if (p.Length < 5 || !Time(p[0], out var t) || t < lim) continue;
                l.Add(new GiroRec { Utc = t, Cs = D(p[1]), FoF2 = D(p[2]), Muf = D(p[3]), FoEs = D(p[4]), HEs = p.Length > 5 ? D(p[5]) : double.NaN });
            }
            lock (s.Recs) { s.Recs.Clear(); s.Recs.AddRange(l); }
        }
        catch { }
    }

    void SaveCache(GiroStation s)
    {
        if (_dir == null) return;
        try
        {
            var sb = new StringBuilder();
            foreach (var r in s.Snapshot())
                sb.Append(r.Utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append(';').Append(S(r.Cs)).Append(';').Append(S(r.FoF2)).Append(';')
                  .Append(S(r.Muf)).Append(';').Append(S(r.FoEs)).Append(';').Append(S(r.HEs)).Append('\n');
            File.WriteAllText(Path.Combine(_dir, s.Code + ".csv"), sb.ToString());
        }
        catch { }
    }

    static bool Time(string s, out DateTime t)
    {
        bool ok = DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t);
        if (ok) t = DateTime.SpecifyKind(t, DateTimeKind.Utc);
        return ok;
    }
    static double D(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    static string S(double v) => double.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Tutte le stazioni, due richieste alla volta (il servizio risponde 429 a chi ne fa troppe); per ognuna solo i dati dopo l'ultimo ionogramma in archivio.</summary>
    public async Task LoadAsync(HttpClient http, CancellationToken ct)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            int fail = 0;
            using (var sem = new SemaphoreSlim(2))
                await Task.WhenAll(Stations.Select(async s =>
                {
                    await sem.WaitAsync(ct);
                    try { if (DateTime.UtcNow < _pause || !await FetchAsync(http, s, ct)) Interlocked.Increment(ref fail); }
                    finally { sem.Release(); }
                }));
            // GIRO non risponde o chiede di rallentare: gli ultimi valori delle stesse ionosonde si prendono da KC2G, con una richiesta sola
            bool backup = false;
            if (fail > 0) try { backup = await FromKc2g(http, ct); } catch (Exception ex) when (!(ex is OperationCanceledException)) { ErrorLog.Write("ionosonde da KC2G", ex); }
            Failed = fail;
            Loaded = DateTime.UtcNow;
            Count();
            Status = backup ? L.F("GIRO (tramite KC2G): {0} ionosonde aggiornate su {1}", FreshCount, Stations.Count) : fail == Stations.Count ? "GIRO ⚠ " + (Stations[0].Error ?? "") : L.F("GIRO: {0} ionosonde aggiornate su {1}", FreshCount, Stations.Count);
        }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    DateTime _pause = DateTime.MinValue;

    async Task<bool> FromKc2g(HttpClient http, CancellationToken ct)
    {
        string js;
        using (var r = await http.GetAsync("https://prop.kc2g.com/api/stations.json", ct)) js = await Compat.ReadString(r.EnsureSuccessStatusCode().Content, ct);
        AddKc2g(js, DateTime.UtcNow);
        return true;   // anche se non c'era niente di più nuovo
    }

    /// <summary>Aggiunge gli ultimi valori di stations.json di KC2G (stesse sigle URSI di GIRO) alle stazioni rimaste indietro.</summary>
    public int AddKc2g(string json, DateTime now)
    {
        int n = 0;
        using (var doc = JsonDocument.Parse(json))
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                double V(string k) => !e.TryGetProperty(k, out var v) ? double.NaN : v.ValueKind == JsonValueKind.Number ? v.GetDouble() : v.ValueKind == JsonValueKind.String ? D(v.GetString()) : double.NaN;
                if (!e.TryGetProperty("station", out var st) || !st.TryGetProperty("code", out var c) || !e.TryGetProperty("time", out var tm) || !Time(tm.GetString(), out var t)) continue;
                var s = Stations.FirstOrDefault(x => x.Code == c.GetString());
                if (s == null || (now - t).TotalHours > HistoryHours || s.Last != null && s.Last.Utc >= t) continue;
                lock (s.Recs) s.Recs.Add(new GiroRec { Utc = t, Cs = V("cs"), FoF2 = V("fof2"), Muf = V("mufd"), FoEs = V("foes"), HEs = double.NaN });
                s.Error = ""; n++;
                SaveCache(s);
            }
        return n;
    }

    async Task<bool> FetchAsync(HttpClient http, GiroStation s, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var from = now.AddHours(-24);
        var last = s.Last;
        if (last != null && last.Utc > from) from = last.Utc.AddSeconds(1);
        async Task<string> Ask(bool hes)
        {
            using (var r = await http.GetAsync(Url + "?ursiCode=" + s.Code + "&charName=" + Uri.EscapeDataString(hes ? "foF2,MUF(D),foEs,h`Es" : "foF2,MUF(D),foEs") +
                       "&fromDate=" + Uri.EscapeDataString(from.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture)) +
                       "&toDate=" + Uri.EscapeDataString(now.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture)), ct))
            {
                if ((int)r.StatusCode == 429) _pause = DateTime.UtcNow.AddHours(1);
                return await Compat.ReadString(r.EnsureSuccessStatusCode().Content, ct);
            }
        }
        List<GiroRec> add;
        bool withHes = _hes;
        try
        {
            var txt = await Ask(withHes);
            add = Parse(txt);
            // se il servizio non accetta h'Es si torna alle tre caratteristiche di sempre
            if (withHes && add.Count == 0 && txt.IndexOf("rror", StringComparison.OrdinalIgnoreCase) >= 0) { add = Parse(await Ask(false)); _hes = false; }
        }
        catch (Exception ex) { s.Error = ex.Message; return false; }
        s.Error = "";
        lock (s.Recs)
        {
            var t = s.Recs.Count > 0 ? s.Recs[s.Recs.Count - 1].Utc : DateTime.MinValue;
            foreach (var r in add) if (r.Utc > t) { s.Recs.Add(r); t = r.Utc; }
            s.Recs.RemoveAll(r => r.Utc < now.AddHours(-HistoryHours));
        }
        if (add.Count > 0) SaveCache(s);
        return true;
    }

    /// <summary>Righe "2026-11-15T13:45:00.000Z 85 6.250 // 18.40 // 4.10 //": ora, CS, poi valore e QD per ogni caratteristica.</summary>
    public static List<GiroRec> Parse(string txt)
    {
        var l = new List<GiroRec>();
        foreach (var line0 in (txt ?? "").Split('\n'))
        {
            var line = line0.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 7 || !Time(p[0], out var t)) continue;
            l.Add(new GiroRec { Utc = t, Cs = D(p[1]), FoF2 = D(p[2]), Muf = D(p[4]), FoEs = D(p[6]), HEs = p.Length >= 9 ? D(p[8]) : double.NaN });
        }
        return l.OrderBy(r => r.Utc).ToList();
    }
}
