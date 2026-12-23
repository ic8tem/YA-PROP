// Mappe della previsione: VOACAP dalla mia stazione a tutto il mondo (o verso di essa) su una griglia di 4 gradi, per tutte le bande
// in una volta, più lo strato Es. Un'ora si calcola una volta sola: banda, grandezza e correzioni si applicano dopo, senza rifare il conto.
namespace YaProp.Core.Prop;

/// <summary>Grandezze che si possono vedere sulla mappa.</summary>
public static class CoverageKind
{
    public const string Quality = "quality", Reach = "reach", Snr = "snr", Rel = "rel", Best = "best", Muf = "muf", FoEs = "foes", EsMuf = "esmuf", EsProb = "esprob";
    public static readonly string[] All = { Quality, Reach, Snr, Rel, Best, Muf, FoEs, EsMuf, EsProb };
    /// <summary>Nomi per il menu (chiavi di traduzione), nell'ordine di All.</summary>
    public static readonly string[] Names = { "Qualità della propagazione, per banda", "Dove arrivo io", "SNR della banda", "Affidabilità della banda", "Banda migliore", "MUF che raggiungo, per zona", "foEs", "MUF dello strato Es", "Es a 50 MHz: probabilità" };

    /// <summary>Gradini della qualità: SNR mediano (dB in 2500 Hz) con la stazione di riferimento, secondo il modo che passa.</summary>
    public static readonly double[] QualityEdges = { -21, -15, 3, 13 };
    public static readonly string[] QualityNames = { "scarsa: solo FT8", "discreta: anche CW", "buona: anche SSB", "ottima: SSB forte" };
    /// <summary>Gradini di "dove arrivo": parte dei giorni del mese in cui il segnale basta per il modo scelto.</summary>
    public static readonly double[] ReachEdges = { 0.1, 0.3, 0.7 };
    public static readonly string[] ReachNames = { "difficile (10-30%)", "possibile (30-70%)", "probabile (oltre 70%)" };

    /// <summary>La stazione di riferimento della qualità: 100 W, antenna isotropa a tutti e due i capi, stesso rumore della mia.</summary>
    public static PropSettings Reference(PropSettings s)
    {
        var r = s.Clone();
        r.PowerW = 100; r.AntModel = AntModels.Iso; r.BandAnts = new string[PropTable.BandNames.Length]; r.Terrain = false; r.Reverse = false;
        return r;
    }
}

/// <summary>Risultati del motore VOACAP per un'ora UTC: tutte le bande e la MUF del circuito.</summary>
public sealed class CoverageHour
{
    public const double Step = 4;
    public const int NLat = 45, NLon = 90;   // centri da -88 a +88 e da -178 a +178
    public int Hour;
    public readonly float[][] Snr = Grids(), Lo = Grids(), Hi = Grids();   // SNR mediano in 2500 Hz e scarti dei decili
    public readonly float[] Muf = Grid();

    static float[] Grid() { var a = new float[NLat * NLon]; for (int i = 0; i < a.Length; i++) a[i] = float.NaN; return a; }
    static float[][] Grids() => PropTable.BandMHz.Select(_ => Grid()).ToArray();
    public static float[] NewGrid() => Grid();
    public static LatLon Center(int k) => new LatLon(-88 + k / NLon * Step, -178 + k % NLon * Step);

    /// <summary>Punto della griglia più vicino.</summary>
    public static int CellOf(LatLon p) => Math.Max(0, Math.Min(NLat - 1, (int)Math.Round((p.Lat + 88) / Step))) * NLon + ((int)Math.Round((p.Lon + 178) / Step) % NLon + NLon) % NLon;

    public static void Rows(Action<int> row, CancellationToken ct) =>
        Parallel.For(0, NLat, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, row);

    /// <summary>Tutte le bande insieme: il percorso si calcola una volta, le frequenze in più costano poco (mezzo secondo in tutto con 4 processori).</summary>
    public static CoverageHour Compute(LatLon home, PropSettings s, double ssn, int month, int hour, IVoaAntenna ant, CancellationToken ct)
    {
        var c = new CoverageHour { Hour = hour };
        bool myTx = !s.Reverse;
        Rows(i =>
        {
            var e = PropForecast.Engine(s, home, ssn, month, ant, myTx);
            e.Pm.LongPath = false;
            for (int k = i * NLon; k < (i + 1) * NLon; k++)
            {
                var p = Center(k);
                if (Geo.DistKm(home, p) < 150) continue;
                var a = myTx ? home : p;
                var b = myTx ? p : home;
                try
                {
                    e.Pm.TxLoc = GeoPoint.FromDeg(a.Lat, a.Lon);
                    e.RxLoc = GeoPoint.FromDeg(b.Lat, b.Lon);
                    e.UtcTime = hour / 24.0;
                    e.Freqs = PropTable.BandMHz.ToArray();
                    e.Predict();
                    c.Muf[k] = (float)e.MufCalc.Muf;
                    for (int f = 0; f < PropTable.BandMHz.Length; f++)
                    {
                        var cell = PropForecast.Cell(e, e.Results[f], myTx);
                        c.Snr[f][k] = (float)cell.Snr; c.Lo[f][k] = (float)cell.Snr10; c.Hi[f][k] = (float)cell.Snr90;
                    }
                }
                catch { }
            }
        }, ct);
        FillNear(home, c.Snr.Concat(c.Lo).Concat(c.Hi).Append(c.Muf));
        return c;
    }

    /// <summary>
    /// I punti troppo vicini alla stazione non si calcolano e lasciavano un buco quadrato attorno a casa: prendono la media dei punti accanto
    /// (Claude, 22/12/2026).
    /// </summary>
    public static void FillNear(LatLon home, IEnumerable<float[]> grids)
    {
        var near = Enumerable.Range(0, NLat * NLon).Where(k => Geo.DistKm(home, Center(k)) < 150).ToList();
        if (near.Count == 0) return;
        foreach (var a in grids)
        {
            var add = new Dictionary<int, float>();
            foreach (int k in near)
            {
                if (!float.IsNaN(a[k])) continue;
                int i = k / NLon, j = k % NLon; double sum = 0; int n = 0;
                for (int di = -1; di <= 1; di++)
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        if (i + di < 0 || i + di >= NLat) continue;
                        float v = a[(i + di) * NLon + (j + dj + NLon) % NLon];
                        if (!float.IsNaN(v)) { sum += v; n++; }
                    }
                if (n > 0) add[k] = (float)(sum / n);
            }
            foreach (var x in add) a[x.Key] = x.Value;
        }
    }
}

/// <summary>Strato Es per un'ora UTC sulla stessa griglia: foEs del luogo, MUF Es e probabilità a 50 MHz del percorso dalla mia stazione.</summary>
public sealed class EsHour
{
    public int Hour, Stations;
    public readonly float[] FoEs = CoverageHour.NewGrid(), Muf = CoverageHour.NewGrid(), Prob50 = CoverageHour.NewGrid();

    public static EsHour Compute(LatLon home, int month, double ssn, int hour, List<EsObs> obs, double hoursFromNow, CancellationToken ct)
    {
        var c = new EsHour { Hour = hour, Stations = obs?.Count ?? 0 };
        var m = new EsModel(month, ssn, hour, obs, hoursFromNow);
        CoverageHour.Rows(i =>
        {
            for (int k = i * CoverageHour.NLon; k < (i + 1) * CoverageHour.NLon; k++)
            {
                var p = CoverageHour.Center(k);
                c.FoEs[k] = (float)m.At(p).Fo;
                if (Geo.DistKm(home, p) < 100) continue;
                var r = m.Path(home, p);
                if (r.Hops == 0) continue;
                c.Muf[k] = (float)r.Muf;
                c.Prob50[k] = (float)m.Probability(home, p, 50.313);
            }
        }, ct);
        CoverageHour.FillNear(home, new[] { c.Muf, c.Prob50 });
        return c;
    }
}

/// <summary>Quello che si vede sulla mappa: un'ora, una grandezza e una banda, con le correzioni degli spot già applicate.</summary>
public sealed class PropCoverage
{
    public string Kind = CoverageKind.Snr;
    public string Band = "";                    // vuota dove la grandezza non dipende dalla banda
    public int Hour;
    public bool IsNow;
    public double ReqSnr, Ssn, Corr;
    public string Mode = "", Ant = "";
    public bool Reverse;
    public double PowerW;
    public int EsStations, Version;
    /// <summary>Coppie FT8 dei dintorni con cui la mappa è stata corretta (0 = nessuna).</summary>
    public int AreaPairs;
    /// <summary>Valore da colorare (dB, 0-1, MHz o indice della banda) e affidabilità, che regola quanto il colore è pieno.</summary>
    public float[] Val, Rel;
    float[] _muf;

    public static double DecayFrom(int hour, int nowHour) { int d = Math.Abs(hour - nowHour); return Math.Min(d, 24 - d); }

    /// <param name="band">Indice in PropTable.BandNames; -1 = 6 m, che VOACAP non calcola: al posto dell'SNR si vede la probabilità dell'Es.</param>
    public static PropCoverage View(CoverageHour f, EsHour es, string kind, int band, double[] corr, PropSettings s, double ssn, int nowHour, SpotField field = null)
    {
        if (band < 0 && (kind == CoverageKind.Snr || kind == CoverageKind.Rel || kind == CoverageKind.Quality || kind == CoverageKind.Reach)) kind = CoverageKind.EsProb;
        bool isEs = kind == CoverageKind.FoEs || kind == CoverageKind.EsMuf || kind == CoverageKind.EsProb;
        int hour = isEs ? es.Hour : f.Hour;
        double decay = Math.Exp(-DecayFrom(hour, nowHour) / 2);   // come nella tabella: la correzione vale per le ore vicine all'adesso
        var c = new PropCoverage
        {
            Kind = kind, Hour = hour, IsNow = hour == nowHour, ReqSnr = s.ReqSnr, Ssn = ssn, PowerW = s.PowerW, EsStations = es?.Stations ?? 0,
            Mode = PropSettings.Modes[Math.Max(0, Math.Min(PropSettings.Modes.Length - 1, s.Mode))], _muf = isEs ? es.Muf : f.Muf, Reverse = s.Reverse,
        };
        double Ck(int b, int k) => (field == null ? corr[b] : field.Total(b, k, corr[b], f.Snr[b][k])) * decay;
        double RelAt(int b, int k) => PropForecast.RelWith(new PropCell { Snr = f.Snr[b][k], Snr10 = f.Lo[b][k], Snr90 = f.Hi[b][k] }, Ck(b, k), s.ReqSnr);
        int n = CoverageHour.NLat * CoverageHour.NLon;
        switch (kind)
        {
            case CoverageKind.FoEs: c.Val = es.FoEs; break;
            case CoverageKind.EsMuf: c.Val = es.Muf; break;
            case CoverageKind.EsProb: c.Val = es.Prob50; break;
            case CoverageKind.Muf: c.Val = f.Muf; break;
            case CoverageKind.Best:
                c.Val = CoverageHour.NewGrid(); c.Rel = CoverageHour.NewGrid();
                for (int k = 0; k < n; k++)
                {
                    if (float.IsNaN(f.Muf[k])) continue;
                    // stessa regola di PropTable.Best
                    int best = -1; double br = 0, bs = 0;
                    for (int b = 0; b < PropTable.BandMHz.Length; b++)
                    {
                        double r = RelAt(b, k), v = f.Snr[b][k] + Ck(b, k);
                        if (double.IsNaN(r) || r < 0.1) continue;
                        if (best < 0 || r > br + 0.02 || Math.Abs(r - br) <= 0.02 && v > bs) { best = b; br = r; bs = v; }
                    }
                    c.Val[k] = best; c.Rel[k] = (float)br;
                }
                break;
            default:
                c.Band = PropTable.BandNames[band]; c.Corr = corr[band] * decay; if (field != null && decay > 0.1) c.AreaPairs = field.Pairs[band]; c.Ant = s.AntText(band);
                c.Val = CoverageHour.NewGrid(); c.Rel = CoverageHour.NewGrid();
                for (int k = 0; k < n; k++)
                {
                    if (float.IsNaN(f.Snr[band][k])) continue;
                    c.Rel[k] = (float)RelAt(band, k);
                    c.Val[k] = kind == CoverageKind.Rel || kind == CoverageKind.Reach ? c.Rel[k] : (float)(f.Snr[band][k] + Ck(band, k));
                }
                break;
        }
        return c;
    }

    static double Interp(float[] a, double lat, double lon, bool nearest)
    {
        const int NLat = CoverageHour.NLat, NLon = CoverageHour.NLon;
        double fi = (lat + 88) / CoverageHour.Step, fj = (lon + 178) / CoverageHour.Step;
        if (fi < 0) fi = 0; if (fi > NLat - 1) fi = NLat - 1;
        while (fj < 0) fj += NLon; while (fj >= NLon) fj -= NLon;
        int i0 = (int)Math.Floor(fi), j0 = (int)Math.Floor(fj);
        int i1 = Math.Min(NLat - 1, i0 + 1), j1 = (j0 + 1) % NLon;
        double ti = fi - i0, tj = fj - j0;
        double S(int i, int j) => a[i * NLon + j];
        double v00 = S(i0, j0), v01 = S(i0, j1), v10 = S(i1, j0), v11 = S(i1, j1);
        if (nearest || double.IsNaN(v00) || double.IsNaN(v01) || double.IsNaN(v10) || double.IsNaN(v11)) return S(ti < 0.5 ? i0 : i1, tj < 0.5 ? j0 : j1);
        return (v00 * (1 - tj) + v01 * tj) * (1 - ti) + (v10 * (1 - tj) + v11 * tj) * ti;
    }

    /// <summary>Valore e affidabilità nel punto; NaN dove non si calcola. La banda migliore non si interpola.</summary>
    public (double Val, double Rel) At(double lat, double lon) =>
        (Interp(Val, lat, lon, Kind == CoverageKind.Best), Rel == null ? double.NaN : Interp(Rel, lat, lon, Kind == CoverageKind.Best));

    /// <summary>MUF del percorso nel punto (dello strato Es per le mappe Es).</summary>
    public double MufAt(double lat, double lon) => Interp(_muf, lat, lon, false);
}
