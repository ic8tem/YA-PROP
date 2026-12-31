using System.Globalization;
using System.Text.RegularExpressions;

namespace YaProp.Core;

/// <summary>Da quale parte sta il nominativo dell'utente: lui viene sentito, oppure è lui che sente.</summary>
public enum SpotDir { HeardMe, IHeard }

/// <summary>Un rapporto di ricezione che riguarda il nominativo dell'utente.</summary>
public sealed class SpotItem
{
    public DateTime Time;          // UTC
    public string Source = "";     // PSK, RBN, DM4X, CL2
    public SpotDir Dir;
    public string Tx = "", Rx = "";
    public string TxGrid = "", RxGrid = "";
    public int? Snr;
    public double FreqKHz;
    public string Band = "";
    public string Mode = "";
    /// <summary>La stazione all'altro capo (chi mi sente, o chi sento io).</summary>
    public string Other => Dir == SpotDir.HeardMe ? Rx : Tx;
    public string OtherGrid => Dir == SpotDir.HeardMe ? RxGrid : TxGrid;
    // posizione risolta (CALL3.TXT, locatore ricevuto o cty.dat)
    public LatLon Pos;
    public bool HasPos;
    public bool PosApprox;         // solo il paese (cty.dat)
    public string PosSource = "";  // spot, call3, cty
    public double Km, Az;
}

/// <summary>Spot in memoria: per ogni direzione, stazione e banda si tiene l'ultimo (con il miglior SNR del minuto).</summary>
public sealed class SpotStore
{
    readonly object _lock = new object();
    readonly Dictionary<string, SpotItem> _map = new Dictionary<string, SpotItem>(StringComparer.Ordinal);
    public long Version;

    public void Add(SpotItem s)
    {
        if (string.IsNullOrEmpty(s.Other)) return;
        var key = (s.Dir == SpotDir.HeardMe ? "M|" : "I|") + s.Other + "|" + s.Band + "|" + s.Source;
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var o) && o.Time > s.Time) return;
            if (s.OtherGrid == "" && o != null && o.OtherGrid != "")
            {
                if (s.Dir == SpotDir.HeardMe) s.RxGrid = o.RxGrid; else s.TxGrid = o.TxGrid;
            }
            _map[key] = s;
            Version++;
        }
    }

    public List<SpotItem> Snapshot(DateTime nowUtc, int maxAgeMin)
    {
        var cut = nowUtc.AddMinutes(-maxAgeMin);
        lock (_lock) return _map.Values.Where(s => s.Time >= cut).ToList();
    }

    public void Prune(DateTime nowUtc, int maxAgeMin)
    {
        var cut = nowUtc.AddMinutes(-maxAgeMin);
        lock (_lock)
            foreach (var k in _map.Where(kv => kv.Value.Time < cut).Select(kv => kv.Key).ToList()) _map.Remove(k);
    }

    public int Count { get { lock (_lock) return _map.Count; } }
    public void Clear() { lock (_lock) { _map.Clear(); Version++; } }
}

/// <summary>Righe "DX de" dei cluster telnet (RBN, DM4X, DXMAPS) che riguardano il nominativo dell'utente.</summary>
public static class ClusterParser
{
    static readonly Regex ReSpot = new Regex(@"^DX de\s+([^:\s]+):?\s+([0-9]+(?:\.[0-9]+)?)\s+(\S+)\s+(.*?)\s*([0-9]{4})Z", RegexOptions.Compiled);
    static readonly Regex ReDb = new Regex(@"([-+]?[0-9]{1,3})\s*dB", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static readonly Regex ReLoc = new Regex(@"\b([A-R]{2}[0-9]{2}(?:[A-X]{2})?)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static readonly Regex ReSuffix = new Regex(@"-(#|[0-9]{1,2})$", RegexOptions.Compiled);
    static readonly string[] Modes = { "FT8", "FT4", "CW", "RTTY", "PSK31", "PSK63", "JT65", "JT9", "Q65", "MSK144", "FST4", "FST4W", "WSPR", "SSB", "USB", "LSB", "FM", "AM", "BPSK", "JS8" };

    public static string CleanCall(string c)
    {
        c = (c ?? "").Trim().ToUpperInvariant().TrimEnd(':');
        return ReSuffix.Replace(c, "");
    }

    /// <summary>Nominativo base di un ricevitore automatico: toglie -SDR, /SDR, -# e -1…-99 (skimmer RBN, ricevitori PSKReporter).</summary>
    public static string SkimmerBase(string c)
    {
        c = (c ?? "").Trim().ToUpperInvariant();
        foreach (var suf in new[] { "-SDR", "/SDR", "-#", "/#" })
            if (c.EndsWith(suf)) c = c.Substring(0, c.Length - suf.Length);
        return ReSuffix.Replace(c, "");
    }

    /// <summary>
    /// Legge una riga di cluster. Restituisce lo spot solo se riguarda myCall: come DX (mi hanno sentito) o come chi spotta
    /// (ho sentito io, con il proprio skimmer). Il primo locatore del commento è quello di chi spotta (stile DM4X "KN09tp&lt;&gt;JN70").
    /// </summary>
    public static SpotItem Parse(string line, string source, string myCall, DateTime nowUtc) => Mine(ParseAny(line, source, nowUtc), myCall);

    /// <summary>Segna la direzione se lo spot riguarda myCall; altrimenti null.</summary>
    public static SpotItem Mine(SpotItem s, string myCall)
    {
        if (s == null) return null;
        var me = (myCall ?? "").ToUpperInvariant();
        if (s.Tx == me) { s.Dir = SpotDir.HeardMe; return s; }
        if (SkimmerBase(s.Rx) == me) { s.Dir = SpotDir.IHeard; return s; }
        return null;
    }

    /// <summary>Legge una riga qualsiasi, di chiunque sia lo spot (null se non è una riga "DX de").</summary>
    public static SpotItem ParseAny(string line, string source, DateTime nowUtc)
    {
        var m = ReSpot.Match((line ?? "").Trim());
        if (!m.Success) return null;
        if (!double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double f)) return null;
        var spotter = CleanCall(m.Groups[1].Value);
        var dx = CleanCall(m.Groups[3].Value);
        var comment = m.Groups[4].Value.Trim();
        var s = new SpotItem
        {
            Time = nowUtc,
            Source = source,
            Tx = dx,
            Rx = spotter,
            FreqKHz = f,
            Band = Bands.FromKHz(f),
        };
        var dbm = ReDb.Match(comment);
        if (dbm.Success && int.TryParse(dbm.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var snr)) s.Snr = snr;
        var up = comment.ToUpperInvariant();
        foreach (var tok in up.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (Modes.Contains(tok)) { s.Mode = tok == "USB" || tok == "LSB" ? "SSB" : tok; break; }
        }
        var locs = new List<string>();
        foreach (Match lm in ReLoc.Matches(comment))
        {
            var lu = lm.Value.ToUpperInvariant();
            if (lu == s.Mode) continue;
            if (Locator.IsValid(lu)) locs.Add(lu);
        }
        // DM4X: "KN09tp<>JN70" = locatore di chi spotta <> locatore del DX
        if (locs.Count >= 2) { s.RxGrid = locs[0]; s.TxGrid = locs[1]; }
        else if (locs.Count == 1 && source == "DM4X") s.RxGrid = locs[0];
        return s;
    }
}

/// <summary>SNR scritto come nelle decodifiche: +2, -13, "?" se manca.</summary>
/// <summary>Descrizione degli spot nei fumetti della previsione e nell'elenco «Chi mi sente».</summary>
public static class SpotText
{
    public static string Source(string s) => s == "PSK" ? "PSKReporter" : s == "CL2" ? "cluster" : s;
    /// <summary>SNR previsto: sotto i -40 dB il numero non dice più niente, la banda è chiusa.</summary>
    public static string Pred(double p) => p < -40 ? "< -40" : SnrScale.Text((int)Math.Round(p));
    public static string KHz(double hz) => (hz / 1000).ToString("0.0##", CultureInfo.InvariantCulture);
    /// <summary>Frequenze di chiamata (kHz) di FT8 e FT4 in HF e 6 m.</summary>
    static readonly double[] Ft8 = { 1840, 3573, 5357, 7074, 10136, 14074, 18100, 21074, 24915, 28074, 50313, 50323 }, Ft4 = { 3575, 7047.5, 10140, 14080, 18104, 21140, 24919, 28180, 50318 };
    /// <summary>
    /// Dove mettere la radio (Hz) per lo spot. In CW e in fonia è la frequenza dello spot; nei modi digitali lo spot comprende il tono audio, e
    /// la radio va sulla frequenza di chiamata subito sotto o, se non è una di quelle, circa 1500 Hz sotto.
    /// </summary>
    public static double DialHz(SpotItem s)
    {
        double f = s.FreqKHz;
        if (f <= 0) return 0;
        if (s.Mode == "FT8" || s.Mode == "FT4")
        {
            var d = (s.Mode == "FT8" ? Ft8 : Ft4).Where(x => f >= x - 0.05 && f <= x + 3.2).DefaultIfEmpty(0).Max();
            if (d > 0) return d * 1000;
            if (s.Source == "PSK") return Math.Floor(f - 1) * 1000;
        }
        return Math.Round(f * 1000);
    }
    public static string Age(DateTime utc) => L.F("{0} min fa", Math.Max(0, (int)(DateTime.UtcNow - utc).TotalMinutes));

    /// <summary>Gli spot confrontati di una banda, uno per riga: verso, stazione, SNR ricevuto e previsto, modo, fonte, distanza, minuti fa.</summary>
    public static string Lines(BandCheck c, int max)
    {
        if (c == null || c.Items.Count == 0) return "";
        // prima quelli che entrano nella correzione
        var l = c.Items.OrderByDescending(x => x.Used).ThenByDescending(x => x.Spot.Time).ToList();
        var t = string.Join("\n", l.Take(max).Select(x => L.F(x.Spot.Dir == SpotDir.HeardMe ? "mi sente {0}" : "sento {0}", x.Spot.Other)
            + "  " + SnrScale.Text(x.Spot.Snr) + " dB (" + L.F("previsto {0}", Pred(x.Pred)) + ")  " + x.Spot.Mode + "  " + Source(x.Spot.Source)
            + "  " + x.Spot.Km.ToString("N0", L.Culture) + " km  " + Age(x.Spot.Time)));
        return l.Count > max ? t + "\n" + L.F("… e altri {0}", l.Count - max) : t;
    }
}

public static class SnrScale
{
    public static string Text(int? snr) => snr.HasValue ? (snr.Value > 0 ? "+" + snr.Value : snr.Value.ToString(CultureInfo.InvariantCulture)) : "?";
}
