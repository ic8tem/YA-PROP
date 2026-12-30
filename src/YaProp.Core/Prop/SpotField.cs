// La mappa corretta con gli spot FT8 dei dintorni (richiesta di IC8TEM, 22/12/2026: «media pesata con gli spot pskreporter»): l'SNR
// misurato fra le stazioni vicine a me e il resto del mondo si confronta, punto per punto, con quello previsto per la stazione di
// riferimento (100 W, antenna isotropa). La media pesata delle differenze sposta la previsione dove ci sono spot, e solo lì.
namespace YaProp.Core.Prop;

/// <summary>SNR degli spot FT8 dei dintorni, l'ultimo di ogni coppia di stazioni.</summary>
public sealed class SpotSnrStore
{
    public struct Obs { public DateTime Utc; public int Band, Cell; public float Snr; public bool NearTx; public string Tx, Rx, Source; }
    readonly Dictionary<string, Obs> _obs = new Dictionary<string, Obs>();
    readonly object _lock = new object();
    int _adds;

    /// <summary>nearTx = trasmette la stazione vicina (si arriva là); far = posizione dell'altro capo.</summary>
    public void Add(DateTime utc, string band, string tx, string rx, LatLon far, int snr, bool nearTx, string source = "")
    {
        int b = Array.IndexOf(PropTable.BandNames, band); var now = DateTime.UtcNow;
        if (b < 0 || (now - utc).TotalMinutes > 60) return;
        if (utc > now) utc = now;
        string key = b + "|" + tx + ">" + rx;
        lock (_lock)
        {
            if (_obs.TryGetValue(key, out var o) && o.Utc > utc) return;
            _obs[key] = new Obs { Utc = utc, Band = b, Cell = CoverageHour.CellOf(far), Snr = snr, NearTx = nearTx, Tx = tx, Rx = rx, Source = source };
            if (++_adds % 2000 == 0) foreach (var k in _obs.Where(x => (now - x.Value.Utc).TotalMinutes > 60).Select(x => x.Key).ToList()) _obs.Remove(k);
        }
    }

    public void Clear() { lock (_lock) _obs.Clear(); }
    public List<Obs> Snapshot() { lock (_lock) return _obs.Values.ToList(); }
}

/// <summary>Correzione di tutte le bande sulla griglia della mappa, valida per l'ora in cui è stata calcolata.</summary>
public sealed class SpotField
{
    const double HalfLifeMin = 15, RangeKm = 900, Prior = 3, MaxDb = 15, MaxCellWeight = 30, Floor = -30;
    /// <summary>[banda][punto]: correzione in dB già ridotta verso zero dove gli spot sono pochi, e fiducia 0-1.</summary>
    public readonly float[][] Corr, Conf;
    /// <summary>Coppie di stazioni usate, per banda.</summary>
    public readonly int[] Pairs = new int[PropTable.BandNames.Length];
    sealed class Bin { public LatLon Pos; public double W, Snr, Pred; public int N; }
    readonly List<Bin>[] _bins;
    List<SpotSnrStore.Obs> _obs = new List<SpotSnrStore.Obs>();
    public int Version;

    SpotField()
    {
        int nb = PropTable.BandNames.Length;
        Corr = new float[nb][]; Conf = new float[nb][]; _bins = new List<Bin>[nb];
    }

    /// <param name="reference">Previsione di riferimento per l'ora attuale.</param>
    /// <param name="receiving">Io ricevo: contano di più gli spot in cui la stazione vicina riceve.</param>
    public static SpotField Compute(List<SpotSnrStore.Obs> obs, CoverageHour reference, bool receiving, DateTime now)
    {
        var f = new SpotField { _obs = obs };
        for (int b = 0; b < f.Corr.Length; b++)
        {
            var cells = new Dictionary<int, Bin>();
            foreach (var o in obs)
            {
                double age = (now - o.Utc).TotalMinutes, pred = o.Band == b ? reference.Snr[b][o.Cell] : double.NaN;
                if (age > 60 || double.IsNaN(pred)) continue;
                // recente = pesa di più; il verso opposto al mio dice meno, perché il rumore è quello dell'altro capo
                double w = Math.Pow(0.5, age / HalfLifeMin) * (o.NearTx != receiving ? 1 : 0.4);
                if (!cells.TryGetValue(o.Cell, out var c)) cells[o.Cell] = c = new Bin { Pos = CoverageHour.Center(o.Cell) };
                // sotto i -30 dB la previsione dice solo "chiusa": la differenza non deve esplodere
                c.W += w; c.Snr += w * o.Snr; c.Pred += w * Math.Max(Floor, pred); c.N++;
            }
            var bins = f._bins[b] = cells.Values.ToList();
            f.Pairs[b] = bins.Sum(x => x.N);
            if (bins.Count == 0) continue;
            var corr = f.Corr[b] = new float[CoverageHour.NLat * CoverageHour.NLon]; var conf = f.Conf[b] = new float[corr.Length];
            int band = b;
            Parallel.For(0, CoverageHour.NLat, i =>
            {
                for (int k = i * CoverageHour.NLon; k < (i + 1) * CoverageHour.NLon; k++)
                {
                    var (d, w, _, _, _) = Mean(bins, CoverageHour.Center(k));
                    conf[k] = (float)(w / (w + Prior));
                    corr[k] = (float)(Math.Max(-MaxDb, Math.Min(MaxDb, d)) * conf[k]);
                }
            });
        }
        return f;
    }

    /// <summary>Media pesata attorno a un punto: differenza, peso, SNR misurato, SNR previsto, coppie.</summary>
    static (double Diff, double W, double Snr, double Pred, int N) Mean(List<Bin> bins, LatLon p)
    {
        double sw = 0, ss = 0, sp = 0; int n = 0;
        foreach (var c in bins)
        {
            if (Math.Abs(c.Pos.Lat - p.Lat) > 25) continue;
            double km = Geo.DistKm(p, c.Pos);
            if (km > 2.6 * RangeKm) continue;
            // un quadrato con migliaia di spot non deve coprire i vicini
            double w = Math.Exp(-km * km / (RangeKm * RangeKm)) * Math.Min(c.W, MaxCellWeight) / c.W;
            sw += w * c.W; ss += w * c.Snr; sp += w * c.Pred; if (km <= RangeKm) n += c.N;
        }
        return sw < 1e-6 ? (0, 0, double.NaN, double.NaN, 0) : ((ss - sp) / sw, sw, ss / sw, sp / sw, n);
    }

    /// <summary>SNR misurato e previsto (stazione di riferimento) attorno a un punto, con le coppie entro 900 km; N = 0 se non ce ne sono.</summary>
    public (double Snr, double Pred, int N) Near(int band, LatLon p)
    {
        if (band < 0 || band >= _bins.Length || _bins[band] == null) return (double.NaN, double.NaN, 0);
        var m = Mean(_bins[band], p); return (m.Snr, m.Pred, m.N);
    }

    /// <summary>Le coppie più recenti entro 900 km dal punto: chi trasmetteva, chi riceveva, SNR, fonte, minuti fa.</summary>
    public List<string> Pairs900(int band, LatLon p, int max, out int others)
    {
        var l = _obs.Where(o => o.Band == band && Geo.DistKm(p, CoverageHour.Center(o.Cell)) <= RangeKm).OrderByDescending(o => o.Utc).ToList();
        others = Math.Max(0, l.Count - max);
        return l.Take(max).Select(o => o.Tx + " → " + o.Rx + "  " + SnrScale.Text((int)Math.Round(o.Snr)) + " dB  " + SpotText.Source(o.Source) + "  " + SpotText.Age(o.Utc)).ToList();
    }

    /// <summary>
    /// Correzione totale: quella dei dintorni dove ci sono spot, la mia (own) dove non ce ne sono. snr = SNR previsto lì: se il modello
    /// dà la banda del tutto chiusa ma gli spot arrivano, si parte da -30 dB e non da valori come -90, che resterebbero chiusi comunque.
    /// </summary>
    public double Total(int band, int cell, double own, double snr)
    {
        if (Corr[band] == null) return own;
        double c = Conf[band][cell], w = Prior * c / Math.Max(1e-6, 1 - c);
        return Corr[band][cell] + own * (1 - c) + (snr < Floor ? Math.Min(1, w) * (Floor - snr) : 0);
    }

    /// <summary>"Misurati … previsti …" per il riquadro, il mouse e la tabella; vuoto senza spot.</summary>
    public string Text(int band, LatLon p)
    {
        var (snr, pred, n) = Near(band, p);
        return n == 0 ? "" : L.F("spot FT8 dai dintorni in {0}: misurati {1} dB, previsti {2} dB ({3} coppie)", PropTable.BandNames[band], Sgn(snr), Sgn(pred), n);
    }

    static string Sgn(double v) { double r = Math.Round(v); return (r > 0 ? "+" : "") + (r == 0 ? 0 : r).ToString("0", System.Globalization.CultureInfo.InvariantCulture); }
}
