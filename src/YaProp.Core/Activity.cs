// Che cosa succede in FT8 intorno alla stazione: collegamenti sentiti fra le stazioni vicine e le zone del mondo, per banda, con la
// tendenza e accanto la previsione. Serve solo a capire come si sviluppa la propagazione: sulla mappa non si disegna niente.
using System.Globalization;

namespace YaProp.Core;

/// <summary>Zone del mondo, con qualche punto dove leggere la previsione.</summary>
public static class WorldZones
{
    public static readonly string[] Names =
    {
        "Europa", "Nord Africa e Medio Oriente", "Africa", "Asia centrale e Siberia", "Asia del sud", "Estremo Oriente",
        "Sud-est asiatico", "Oceania", "Nord America est", "Nord America ovest", "Centro America e Caraibi", "Sud America",
    };
    /// <summary>Intestazioni corte delle colonne.</summary>
    public static readonly string[] Short = { "EU", "NAf/ME", "AF", "Siberia", "S Asia", "JA/BY", "SE Asia", "OC", "NA est", "NA ovest", "Caraibi", "SA" };
    public static readonly LatLon[][] Points =
    {
        P(48, 8, 40, -4, 60, 15, 52, 30), P(33, 0, 30, 31, 25, 47), P(6, 5, -1, 37, -29, 25), P(56, 61, 55, 83, 42, 70), P(20, 78, 28, 77, 7, 80), P(36, 138, 32, 118, 37, 127),
        P(14, 101, -6, 107, 14, 121), P(-34, 150, -37, 175, -32, 116), P(40, -75, 45, -75, 33, -84), P(37, -122, 47, -122, 40, -105), P(18, -66, 19, -99, 10, -84), P(-23, -46, -34, -58, 5, -74),
    };
    static LatLon[] P(params double[] v) => Enumerable.Range(0, v.Length / 2).Select(i => new LatLon(v[2 * i], v[2 * i + 1])).ToArray();

    /// <summary>Zona di un punto, a grandi linee.</summary>
    public static int Of(LatLon p)
    {
        double la = p.Lat, lo = p.Lon;
        if (lo >= -170 && lo < -32)
        {
            if (la >= 25 && !(lo < -140 && la < 45)) return lo < -100 ? 9 : 8;
            if (lo < -120) return 7;
            if (la < 7.5 || la < 12.6 && lo > -77) return 11;
            return 10;
        }
        if (lo >= -32 && lo < 50)
        {
            double eu = lo < -12 ? 27 : lo < -1 ? 35.9 : lo < 11 ? 37.4 : lo < 19 ? 35 : lo < 30 ? 34.5 : lo < 45 ? 41 : 43;
            if (la >= eu) return 0;
            return la >= (lo > 35 ? 12 : 18) ? 1 : 2;
        }
        if (lo >= 50 && lo < 100 && la >= 37 || lo >= 100 && la >= 50) return 3;
        if (lo >= 50 && lo < 63) return la >= 12 ? 1 : 2;
        if (lo >= 63 && lo < 93 && la >= -10) return 4;
        if (lo >= 93 && la >= 21) return 5;
        if (lo >= 93 && lo < 141 && la >= -11) return 6;
        return 7;
    }
}

/// <summary>Una casella banda × zona.</summary>
public sealed class ActivityCell
{
    public const int Slots = 12;
    /// <summary>Coppie di stazioni negli ultimi 15 minuti, nei 15 precedenti e nell'ultima ora.</summary>
    public int Now, Before, Hour;
    /// <summary>Coppie per ogni scaglione di 5 minuti, dal più vecchio.</summary>
    public int[] History = new int[Slots];
    public int? BestSnr;
    public string BestPair = "";
    public double MaxKm;
    public string Trend => Now >= Before * 1.3 + 1 ? "↑" : Now <= Before / 1.3 - 1 ? "↓" : Now > 0 ? "→" : "";
}

/// <summary>Spot FT8 con un capo vicino alla stazione, contati a scaglioni di 5 minuti: l'ultima ora.</summary>
public sealed class ActivityStore
{
    public static readonly string[] BandList = PropBands();
    static string[] PropBands() => PropTable.BandNames.Concat(new[] { "6m" }).ToArray();

    sealed class Bin { public readonly HashSet<string> Pairs = new HashSet<string>(); public int? Best; public string BestPair = ""; public double MaxKm; }
    readonly Dictionary<(long slot, int band, int zone), Bin> _bins = new Dictionary<(long, int, int), Bin>();
    readonly object _lock = new object();
    public DateTime LastAdd, FirstAdd;
    public int Version;

    static long Slot(DateTime t) => t.Ticks / TimeSpan.FromMinutes(5).Ticks;

    public void Add(DateTime utc, string band, int zone, string tx, string rx, int? snr, double km)
    {
        int b = Array.IndexOf(BandList, band);
        var now = DateTime.UtcNow;
        if (b < 0 || zone < 0 || (now - utc).TotalMinutes > 60) return;
        if (utc > now) utc = now;
        string pair = tx + " → " + rx;
        lock (_lock)
        {
            var key = (Slot(utc), b, zone);
            if (!_bins.TryGetValue(key, out var bin))
            {
                _bins[key] = bin = new Bin();
                long old = Slot(now) - ActivityCell.Slots;
                foreach (var k in _bins.Keys.Where(k => k.slot < old).ToList()) _bins.Remove(k);
            }
            bin.Pairs.Add(pair);
            if (snr.HasValue && !(bin.Best >= snr)) { bin.Best = snr; bin.BestPair = pair; }
            if (km > bin.MaxKm) bin.MaxKm = km;
            LastAdd = now; if (FirstAdd == default) FirstAdd = now;
            Version++;
        }
    }

    public void Clear() { lock (_lock) { _bins.Clear(); FirstAdd = LastAdd = default; Version++; } }

    /// <summary>Tutte le caselle, [banda, zona].</summary>
    public ActivityCell[,] Snapshot(DateTime now)
    {
        var res = new ActivityCell[BandList.Length, WorldZones.Names.Length];
        for (int b = 0; b < BandList.Length; b++) for (int z = 0; z < WorldZones.Names.Length; z++) res[b, z] = new ActivityCell();
        long s0 = Slot(now);
        var sets = new Dictionary<(int, int, int), HashSet<string>>();   // 0 = adesso, 1 = prima, 2 = ora
        lock (_lock)
            foreach (var kv in _bins)
            {
                int age = (int)(s0 - kv.Key.slot);
                if (age < 0 || age >= ActivityCell.Slots) continue;
                var c = res[kv.Key.band, kv.Key.zone]; var bin = kv.Value;
                c.History[ActivityCell.Slots - 1 - age] = bin.Pairs.Count;
                void U(int w) { if (!sets.TryGetValue((kv.Key.band, kv.Key.zone, w), out var h)) sets[(kv.Key.band, kv.Key.zone, w)] = h = new HashSet<string>(); h.UnionWith(bin.Pairs); }
                U(2); if (age < 3) U(0); else if (age < 6) U(1);
                if (bin.Best.HasValue && !(c.BestSnr >= bin.Best)) { c.BestSnr = bin.Best; c.BestPair = bin.BestPair; }
                c.MaxKm = Math.Max(c.MaxKm, bin.MaxKm);
            }
        foreach (var kv in sets)
        {
            var c = res[kv.Key.Item1, kv.Key.Item2];
            if (kv.Key.Item3 == 0) c.Now = kv.Value.Count; else if (kv.Key.Item3 == 1) c.Before = kv.Value.Count; else c.Hour = kv.Value.Count;
        }
        return res;
    }

    /// <summary>Quadrati a 4 caratteri che toccano il cerchio intorno alla stazione (per le sottoscrizioni di PSKReporter).</summary>
    public static List<string> Squares(LatLon home, double km)
    {
        var l = new List<string>();
        double dLat = km / 111.2, dLon = km / (111.2 * Math.Max(0.1, Math.Cos(home.Lat * Math.PI / 180)));
        for (double la = Math.Floor(home.Lat - dLat) + 0.5; la <= home.Lat + dLat + 0.5; la++)
            for (double lo = Math.Floor((home.Lon - dLon) / 2) * 2 + 1; lo <= home.Lon + dLon + 1; lo += 2)
            {
                if (Math.Abs(la) > 89) continue;
                double x = ((lo + 540) % 360) - 180;
                // il punto del quadrato più vicino alla stazione
                double nla = Math.Max(la - 0.5, Math.Min(la + 0.5, home.Lat)), nlo = Math.Max(lo - 1, Math.Min(lo + 1, home.Lon));
                if (Geo.DistKm(home, new LatLon(nla, ((nlo + 540) % 360) - 180)) > km) continue;
                var g = Locator.FromLatLon(la, x).Substring(0, 4).ToUpperInvariant();
                if (!l.Contains(g)) l.Add(g);
            }
        return l;
    }
}

/// <summary>Una linguetta disegnata: tabella della previsione o attività FT8.</summary>
public interface IPageRenderer
{
    List<HitArea> Hits { get; }
    void Draw(ICanvas g, AppState st, Theme th, double w, double h);
    /// <summary>Rotella del mouse sulla linguetta: scatti in su (positivi) o in giù.</summary>
    void Wheel(int steps);
}

/// <summary>Linguette "Attività FT8" e "Attività CW" (con la Reverse Beacon Network; richiesta di IK6BFH, 30/12/2026), uguali nelle due versioni: bande × zone, spot ascoltati (numero e tendenza) sul colore della previsione.</summary>
public sealed class ActivityRenderer : IPageRenderer
{
    public List<HitArea> Hits { get; } = new List<HitArea>();
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    /// <summary>Attività in CW invece che in FT8.</summary>
    public bool Cw;
    public void Wheel(int steps) { }

    public void Draw(ICanvas g, AppState st, Theme th, double w, double h)
    {
        Hits.Clear();
        g.FillRect(0, 0, w, h, th.Page);
        var now = DateTime.UtcNow;
        double x0 = 12, y = 8;
        g.DrawText(Cw ? L.F("CW fra le stazioni entro {0} km da te e il resto del mondo, {1:HH:mm} UTC", st.ActivityKm, now)
                      : L.F("FT8 fra le stazioni entro {0} km da te e il resto del mondo, {1:HH:mm} UTC", st.ActivityKm, now), x0, y, 13, th.Text, true);
        y += 20;
        var a = Cw ? st.ActivityCw : st.Activity;
        string state = a.FirstAdd == default && Cw ? L.T("Nessuno spot ancora: in CW servono la Reverse Beacon Network o un cluster con la rete skimmer, e skimmer entro il raggio scelto.")
            : a.FirstAdd == default ? L.T("Nessuno spot ancora: servono PSKReporter, DM4X, RBN o un cluster con gli spot FT8 (caselle a sinistra).")
            : (now - a.FirstAdd).TotalMinutes < 30 ? L.T("Raccolta appena iniziata: la tendenza è attendibile dopo mezz'ora.")
            : L.T("Numero = coppie di stazioni sentite negli ultimi 15 minuti; freccia = confronto con i 15 minuti prima.");
        g.DrawText(state, x0, y, 11, th.Muted);
        if (Cw && !st.SrcRbn)
        {
            y += 17;
            string t = L.T("Accendi la Reverse Beacon Network (clic qui)");
            g.DrawText(t, x0, y, 11, th.Accent, true); var m = g.MeasureText(t, 11, true);
            Hits.Add(new HitArea { X = x0, Y = y, W = m.X, H = 16, Text = L.T("telnet.reversebeacon.net porte 7000 (CW/RTTY) e 7001 (FT8/FT4)"), Click = () => st.TurnOnRbn() });
        }
        y += 22;

        var cells = a.Snapshot(now);
        var rel = st.ZoneForecast(Cw ? PropSettings.ModeSnr[2] : -21);
        int nb = ActivityStore.BandList.Length, nz = WorldZones.Names.Length;
        double left = 54, colW = Math.Max(52, Math.Min(108, (w - 2 * x0 - left) / nz)), rowH = Math.Max(26, Math.Min(42, (h - y - 20 - 84) / nb));
        for (int z = 0; z < nz; z++)
        {
            var sz = g.MeasureText(L.T(WorldZones.Short[z]), 11, true);
            g.DrawText(L.T(WorldZones.Short[z]), x0 + left + z * colW + (colW - sz.X) / 2, y, 11, th.Text, true);
            Hits.Add(new HitArea { X = x0 + left + z * colW, Y = y, W = colW, H = 18, Text = L.T(WorldZones.Names[z]) });
        }
        y += 20;
        for (int b = 0; b < nb; b++)
        {
            double ry = y + b * rowH;
            if (b % 2 == 1) g.FillRect(x0, ry, left + nz * colW, rowH, th.Dark ? 0xFF0F192B : 0xFFF7F8FB);
            g.DrawText(ActivityStore.BandList[b], x0 + 6, ry + rowH / 2 - 8, 12, th.Text, true);
            for (int z = 0; z < nz; z++)
            {
                var c = cells[b, z]; double cx = x0 + left + z * colW;
                double r = rel == null ? double.NaN : rel[b, z];
                uint col = double.IsNaN(r) ? 0 : PropRenderer.RelColor(r, th.Dark);
                if (col != 0) g.FillRect(cx + 1, ry + 1, colW - 2, rowH - 2, col);
                bool surprise = c.Now >= 2 && !double.IsNaN(r) && r < 0.1;
                if (surprise) g.StrokeRoundRect(cx + 1.5, ry + 1.5, colW - 3, rowH - 3, 2, 0xFFD97B00, 2);
                if (c.Hour > 0)
                {
                    string txt = c.Now.ToString(Ci) + " " + c.Trend; var sz = g.MeasureText(txt, 13, true);
                    uint fg = th.Dark ? 0xFFF0F4F8 : 0xFF111827;
                    g.DrawText(txt, cx + (colW - sz.X) / 2, ry + 2, 13, c.Now > 0 ? fg : th.Muted, true);
                    // l'ultima ora a scaglioni di 5 minuti
                    int max = Math.Max(1, c.History.Max()); double bw = (colW - 14) / ActivityCell.Slots, bh = Math.Max(4, rowH - 24);
                    for (int i = 0; i < ActivityCell.Slots; i++)
                        if (c.History[i] > 0) { double hh = Math.Max(1.5, bh * c.History[i] / max); g.FillRect(cx + 7 + i * bw, ry + rowH - 3 - hh, Math.Max(1, bw - 1), hh, th.Dark ? 0xFF7FB2E5 : 0xFF1F6FD1); }
                }
                string tip = ActivityStore.BandList[b] + ", " + L.T(WorldZones.Names[z]) + ": " +
                    (c.Hour == 0 ? L.T("nessuno spot nell'ultima ora") : L.F("{0} coppie negli ultimi 15 minuti, {1} nei 15 prima, {2} nell'ultima ora; più lontano {3:N0} km", c.Now, c.Before, c.Hour, c.MaxKm)
                        + (c.BestSnr.HasValue ? L.F("; migliore {0} dB ({1})", SnrScale.Text(c.BestSnr), c.BestPair) : ""))
                    + (double.IsNaN(r) ? "" : ". " + (b == nb - 1 ? L.F("Probabilità dell'Es prevista: {0}%", (r * 100).ToString("0", Ci)) : L.F(Cw ? "Affidabilità prevista per te in CW: {0}%" : "Affidabilità prevista per te in FT8: {0}%", (r * 100).ToString("0", Ci))))
                    + (!Cw && b < nb - 1 && st.Field != null && st.Field.Near(b, WorldZones.Points[z][0]).N > 0 ? "; " + st.Field.Text(b, WorldZones.Points[z][0]) : "")
                    + (surprise ? ". " + L.T("Si sente anche se il modello la dava chiusa.") : "");
                Hits.Add(new HitArea { X = cx, Y = ry, W = colW, H = rowH, Text = tip });
            }
        }
        y += nb * rowH + 8;
        foreach (var n in new[]
        {
            Cw ? L.T("Colore = affidabilità prevista da VOACAP per la tua stazione in CW (-15 dB in 2500 Hz) verso il punto migliore della zona, all'ora attuale; per i 6 m è la probabilità dell'Es.") :
            L.T("Colore = affidabilità prevista da VOACAP per la tua stazione in FT8 (-21 dB) verso il punto migliore della zona, all'ora attuale; per i 6 m è la probabilità dell'Es."),
            L.T("Bordo arancio = la banda è aperta anche se il modello la dava chiusa. Barrette = l'ultima ora, a scaglioni di 5 minuti."),
            L.T("Una casella vuota non vuol dire banda chiusa: può non esserci nessuno in onda o in ascolto."),
        }) { g.DrawText(n, x0, y, 10, th.Muted); y += 15; }
    }
}
