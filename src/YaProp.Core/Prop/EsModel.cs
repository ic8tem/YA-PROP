// foEs, MUF dello strato Es e apertura delle bande alte (fino ai 50 MHz), più la foF2 delle mappe CCIR da confrontare con le
// ionosonde. La foEs è quella delle mappe mensili di VOACAP (mediana e decili, da IONCAP/NTIA), corretta nelle ore vicine
// all'adesso con le ionosonde GIRO recenti. Aggiunta di Claude (22/12/2026) sulla richiesta "mi serve il calcolo delle foes".
using YaProp.Core.Prop;

namespace YaProp.Core;

/// <summary>Una ionosonda contro il modello: ln(foEs misurata / mediana), con la sua età.</summary>
public struct EsObs { public LatLon Pos; public double Ln, AgeMin; }

/// <summary>foEs di un luogo: mediana e scarti logaritmici verso l'alto e verso il basso; Weight = quanto contano le ionosonde (0-1).</summary>
public struct EsValue
{
    public double Fo, SigUp, SigLo, Weight;
    /// <summary>Probabilità che la foEs superi x MHz.</summary>
    public double Above(double x)
    {
        if (x <= 0) return 1;
        double z = Math.Log(x / Fo);
        return 1 - V.CumulativeNormal(z / Math.Max(0.02, z >= 0 ? SigUp : SigLo));
    }
}

/// <summary>Esito su un percorso: MUF Es (mediana), foEs nel punto di riflessione più debole, salti.</summary>
public struct EsPath { public double Muf, Fo; public int Hops; }

/// <summary>Mappe CCIR per un mese, un SSN e un'ora UTC; le chiamate dopo la costruzione si possono fare da più thread.</summary>
public sealed class EsModel
{
    /// <summary>Altezza dello strato e salto più lungo (l'angolo di partenza arriva a circa 1°).</summary>
    public const double HeightKm = 110, MaxHopKm = 2200;
    public const int MaxHops = 3;
    readonly FourierMaps _map = new FourierMaps();
    readonly List<EsObs> _obs;
    readonly double _decay;

    /// <param name="hoursFromNow">Distanza dall'adesso: la correzione delle ionosonde si dimezza circa ogni ora e mezza.</param>
    public EsModel(int month, double ssn, double utcHour, List<EsObs> obs = null, double hoursFromNow = 0)
    {
        _map.SetMonthSsnUtc(month, Math.Max(0, Math.Min(300, ssn)), utcHour / 24.0);
        _obs = obs ?? new List<EsObs>();
        _decay = Math.Exp(-Math.Abs(hoursFromNow) / 2);
    }

    static ControlPoint Pt(LatLon p)
    {
        var c = new ControlPoint { Loc = GeoPoint.FromDeg(p.Lat, p.Lon) };
        c.EastLon = c.Loc.Lon >= 0 ? c.Loc.Lon : V.TWO_PI + c.Loc.Lon;
        new GeoMagneticField().Compute(c);
        return c;
    }

    double Map(VarMapKind k, ControlPoint c) => _map.ComputeVarMap(k, c.MagDip, c.EastLon, Math.Cos(c.Loc.Lat));

    /// <summary>foF2 mediana del mese (onda ordinaria) secondo il CCIR.</summary>
    public double FoF2(LatLon p) => Map(VarMapKind.F2, Pt(p));

    /// <summary>Solo la statistica del mese, senza ionosonde.</summary>
    public EsValue Median(LatLon p)
    {
        var c = Pt(p);
        double m = Math.Max(0.5, Map(VarMapKind.EsM, c));
        double u = Math.Max(m * 1.05, Map(VarMapKind.EsU, c)), l = Math.Max(0.2, Math.Min(m * 0.95, Map(VarMapKind.EsL, c)));
        return new EsValue { Fo = m, SigUp = Math.Log(u / m) / V.NORM_DECILE, SigLo = Math.Log(m / l) / V.NORM_DECILE };
    }

    /// <summary>
    /// foEs corretta: media dei rapporti misurato/mediana delle ionosonde, pesata con la distanza (700 km) e l'età (1 ora) e ridotta
    /// verso la mediana del mese dove le ionosonde sono lontane; vicino a una ionosonda si restringe anche l'incertezza.
    /// </summary>
    public EsValue At(LatLon p)
    {
        var v = Median(p);
        double sw = 0, s = 0;
        foreach (var o in _obs)
        {
            double d = Geo.DistKm(p, o.Pos) / 700;
            if (d > 3) continue;
            double w = Math.Exp(-d * d - o.AgeMin / 60) * _decay;
            sw += w; s += w * o.Ln;
        }
        if (sw <= 0) return v;
        v.Weight = sw / (sw + 0.3);
        v.Fo *= Math.Exp(s / (sw + 0.3));
        double k = Math.Sqrt(1 - 0.7 * v.Weight);
        v.SigUp *= k; v.SigLo *= k;
        return v;
    }

    /// <summary>Fattore della legge della secante per un salto di d km: MUF Es = fattore × foEs (circa 5 a 2000 km).</summary>
    public static double Factor(double d)
    {
        double th = Math.Max(1, Math.Min(d, MaxHopKm)) / (2 * Geo.EarthKm), r = Geo.EarthKm / (Geo.EarthKm + HeightKm);
        double el = Math.Atan((Math.Cos(th) - r) / Math.Sin(th));
        double sin = r * Math.Cos(el);
        return 1 / Math.Sqrt(Math.Max(1e-6, 1 - sin * sin));
    }

    static List<LatLon> Points(LatLon a, LatLon b, out double factor)
    {
        double d = Geo.DistKm(a, b);
        int n = Math.Max(1, (int)Math.Ceiling(d / MaxHopKm));
        factor = Factor(d / n);
        var l = new List<LatLon>();
        if (n > MaxHops) return l;
        double az = Geo.Azimuth(a, b);
        for (int i = 0; i < n; i++) l.Add(Geo.Destination(a, az, d * (i + 0.5) / n));
        return l;
    }

    /// <summary>MUF Es del percorso (il punto più debole decide); Hops = 0 oltre tre salti, dove l'Es non si considera.</summary>
    public EsPath Path(LatLon a, LatLon b)
    {
        var pts = Points(a, b, out var k);
        if (pts.Count == 0) return new EsPath { Muf = double.NaN, Fo = double.NaN };
        double fo = pts.Min(p => At(p).Fo);
        return new EsPath { Fo = fo, Muf = fo * k, Hops = pts.Count };
    }

    /// <summary>Probabilità che lo strato Es rifletta la frequenza su tutto il percorso (prodotto dei salti); 0 oltre tre salti.</summary>
    public double Probability(LatLon a, LatLon b, double mhz)
    {
        var pts = Points(a, b, out var k);
        if (pts.Count == 0) return 0;
        double r = 1;
        foreach (var p in pts) r *= At(p).Above(mhz / k);
        return r;
    }

    /// <summary>
    /// Ionosonde recenti contro la mediana del mese alla stessa ora. Un ionogramma con la foF2 ma senza foEs vuol dire che la traccia
    /// Es non c'era: vale come il decile basso.
    /// </summary>
    public static List<EsObs> Observations(Giro giro, double ssn, DateTime now)
    {
        var res = new List<EsObs>();
        var models = new Dictionary<int, EsModel>();
        foreach (var s in giro.Stations)
        {
            var r = s.Snapshot().LastOrDefault(x => x.Utc <= now && (now - x.Utc).TotalMinutes <= Giro.FreshMin && (x.FoEs > 0 || x.FoF2 > 0));
            if (r == null) continue;
            int key = r.Utc.Month * 100 + r.Utc.Hour;
            if (!models.TryGetValue(key, out var m)) models[key] = m = new EsModel(r.Utc.Month, ssn, r.Utc.Hour + 0.5);
            var v = m.Median(s.Pos);
            double ln = r.FoEs > 0 ? Math.Log(r.FoEs / v.Fo) : -v.SigLo * V.NORM_DECILE;
            res.Add(new EsObs { Pos = s.Pos, Ln = Math.Max(-1.2, Math.Min(1.2, ln)), AgeMin = Math.Max(0, (now - r.Utc).TotalMinutes) });
        }
        return res;
    }

    /// <summary>
    /// SSN effettivo dalle ionosonde: quello che porta la foF2 delle mappe CCIR sui valori misurati nelle ultime 24 ore (mediana).
    /// È il metodo di KC2G e di hfcast-engine; qui serve se l'eSSN di KC2G non si può leggere. Falso con meno di 12 misure.
    /// </summary>
    public static bool EffectiveSsn(Giro giro, DateTime now, out double ssn, out int n)
    {
        var sol = new List<double>();
        var maps = new Dictionary<int, (EsModel, EsModel)>();
        foreach (var s in giro.Stations)
            foreach (var g in s.Snapshot().Where(r => r.FoF2 > 0 && r.Utc <= now && (now - r.Utc).TotalHours <= 24).GroupBy(r => r.Utc.Month * 100 + r.Utc.Hour))
            {
                if (!maps.TryGetValue(g.Key, out var m)) maps[g.Key] = m = (new EsModel(g.Key / 100, 0, g.Key % 100 + 0.5), new EsModel(g.Key / 100, 100, g.Key % 100 + 0.5));
                double f0 = m.Item1.FoF2(s.Pos), f1 = m.Item2.FoF2(s.Pos);
                if (Math.Abs(f1 - f0) < 0.05) continue;
                sol.Add(Math.Max(-25, Math.Min(300, 100 * (g.Average(r => r.FoF2) - f0) / (f1 - f0))));
            }
        n = sol.Count; ssn = 0;
        if (n < 12) return false;
        sol.Sort();
        ssn = Math.Max(0, sol[n / 2]);
        return true;
    }
}
