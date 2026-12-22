// Lobi calcolati con YA-NEC (linguetta Terreno reale, "Esporta CSV"): diagramma verticale vero del modello NEC, da usare come antenna.
// Il file porta tre curve per elevazione da 0 a 180 gradi (oltre 90 = all'indietro): sul terreno reale, sul suolo piatto e in spazio libero.
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace YaProp.Core.Prop;

public sealed class NecLobe
{
    public string File = "", Title = "";
    public double FreqMHz, AzDeg = double.NaN, HeightM = 10;
    /// <summary>Non è scritta nel file: la sceglie l'utente.</summary>
    public bool Vertical;
    public double[] El, Real, Flat, Free;

    /// <summary>Indice della banda (PropTable.BandNames), -1 se la frequenza non è vicina a nessuna.</summary>
    public int Band
    {
        get
        {
            int best = 0;
            for (int b = 1; b < PropTable.BandMHz.Length; b++) if (Math.Abs(Math.Log(FreqMHz / PropTable.BandMHz[b])) < Math.Abs(Math.Log(FreqMHz / PropTable.BandMHz[best]))) best = b;
            return Math.Abs(Math.Log(FreqMHz / PropTable.BandMHz[best])) < 0.12 ? best : -1;
        }
    }

    public static NecLobe Parse(string text, out string err)
    {
        err = "";
        var ci = CultureInfo.InvariantCulture;
        var lines = (text ?? "").Split('\n').Select(x => x.Trim()).Where(x => x != "").ToList();
        if (lines.Count < 20 || !lines[0].StartsWith("# YA-NEC terreno reale", StringComparison.OrdinalIgnoreCase)) { err = L.T("Non è un file di YA-NEC (Terreno reale, «Esporta CSV»)."); return null; }
        var r = new NecLobe { Title = lines[0].Substring(1).Trim() };
        var f = Regex.Match(lines[0], @"([0-9]+(?:\.[0-9]+)?)\s*MHz"); var h = Regex.Match(lines[0], @"antenna\s+(-?[0-9]+(?:\.[0-9]+)?)\s*m"); var a = Regex.Match(lines[0], @"([0-9]+(?:\.[0-9]+)?)\s*°");
        if (!f.Success || !double.TryParse(f.Groups[1].Value, NumberStyles.Float, ci, out r.FreqMHz) || r.FreqMHz <= 0) { err = L.T("Nella prima riga manca la frequenza."); return null; }
        if (h.Success) r.HeightM = Math.Max(0, double.Parse(h.Groups[1].Value, ci));
        if (a.Success) r.AzDeg = double.Parse(a.Groups[1].Value, ci) % 360;
        var rows = new List<double[]>();
        foreach (var l in lines.Skip(1))
        {
            var p = l.Split(';');
            if (p.Length < 4 || !double.TryParse(p[0], NumberStyles.Float, ci, out var e)) continue;
            double V(int i) => double.TryParse(p[i], NumberStyles.Float, ci, out var v) ? v : double.NaN;
            rows.Add(new[] { e, V(1), V(2), V(3) });
        }
        if (rows.Count < 20 || rows[0][0] > 1 || rows[rows.Count - 1][0] < 89) { err = L.T("Il diagramma nel file è incompleto."); return null; }
        rows = rows.OrderBy(x => x[0]).ToList();
        r.El = rows.Select(x => x[0]).ToArray(); r.Real = rows.Select(x => x[1]).ToArray(); r.Flat = rows.Select(x => x[2]).ToArray(); r.Free = rows.Select(x => x[3]).ToArray();
        if (r.Band < 0) { err = L.F("{0} MHz non è in una banda fra i 160 e i 10 m.", r.FreqMHz.ToString("0.###", ci)); return null; }
        return r;
    }

    public static double At(double[] el, double[] g, double e)
    {
        if (e <= el[0]) return g[0];
        if (e >= el[el.Length - 1]) return g[el.Length - 1];
        int i = Array.BinarySearch(el, e); if (i >= 0) return g[i];
        i = ~i - 1;
        double t = (e - el[i]) / (el[i + 1] - el[i]);
        return g[i] + (g[i + 1] - g[i]) * t;
    }

    public bool HasFree => Free.Any(v => v > -90);

    /// <summary>
    /// Campo in spazio libero per il calcolo del terreno. Il file non porta né la fase né l'emisfero sotto l'antenna: la fase si riferisce
    /// al centro e verso il basso si suppone lo stesso diagramma che verso l'alto (vale per dipoli e Yagi orizzontali).
    /// </summary>
    public Func<double, Complex> Field()
    {
        return elDeg =>
        {
            double e = elDeg;
            while (e > 180) e -= 360; while (e < -180) e += 360;
            double g = At(El, Free, Math.Abs(e));
            return double.IsNaN(g) || g < -90 ? Complex.Zero : new Complex(Math.Pow(10, g / 20), 0);
        };
    }
}

/// <summary>I lobi importati: copie dei CSV in Dati/ya-nec; la polarizzazione verticale si ricorda con il suffisso ".V.csv".</summary>
public static class NecLobes
{
    static readonly object _lock = new object();
    static List<NecLobe> _all;
    public static int Version { get; private set; }
    public static string Folder => Path.Combine(Settings.DataDir, "ya-nec");

    public static List<NecLobe> All
    {
        get
        {
            lock (_lock)
            {
                if (_all != null) return _all;
                var l = new List<NecLobe>();
                try
                {
                    if (Directory.Exists(Folder))
                        foreach (var f in Directory.GetFiles(Folder, "*.csv").OrderBy(x => x))
                        {
                            var n = NecLobe.Parse(File.ReadAllText(f), out _);
                            if (n == null) continue;
                            n.File = f; n.Vertical = f.EndsWith(".V.csv", StringComparison.OrdinalIgnoreCase);
                            l.Add(n);
                        }
                }
                catch (Exception ex) { ErrorLog.Write("lobi di YA-NEC", ex); }
                return _all = l.OrderBy(x => x.Band).ThenBy(x => x.AzDeg).ToList();
            }
        }
    }

    static void Changed() { lock (_lock) { _all = null; Version++; } }

    /// <summary>Copia il file fra i dati del programma; restituisce l'errore (vuoto = fatto).</summary>
    public static string Import(string path, bool vertical)
    {
        try
        {
            var txt = File.ReadAllText(path);
            var n = NecLobe.Parse(txt, out var err);
            if (n == null) return err;
            Directory.CreateDirectory(Folder);
            string az = double.IsNaN(n.AzDeg) ? "" : "_" + n.AzDeg.ToString("000", CultureInfo.InvariantCulture);
            string name = PropTable.BandNames[n.Band] + az, other = Path.Combine(Folder, name + (vertical ? ".csv" : ".V.csv"));
            File.WriteAllText(Path.Combine(Folder, name + (vertical ? ".V.csv" : ".csv")), txt);
            if (File.Exists(other)) File.Delete(other);   // stessa banda e stesso azimut: quello nuovo prende il posto del vecchio
            Changed();
            return "";
        }
        catch (Exception ex) { return ex.Message; }
    }

    public static void Remove(NecLobe n) { try { File.Delete(n.File); } catch { } Changed(); }

    public static string Bands => string.Join(" ", All.Select(n => PropTable.BandNames[n.Band]).Distinct());
}

/// <summary>
/// I lobi di YA-NEC come antenna del motore. Entro 5 gradi dall'azimut del file vale la curva sul terreno reale così com'è; agli altri
/// azimut, col terreno acceso, si rifà il calcolo del terreno partendo dal lobo in spazio libero; senza terreno vale la curva sul piatto.
/// </summary>
public sealed class NecAntenna : IVoaAntenna
{
    readonly List<NecLobe> _lobes;
    readonly Func<double, TerrainProfile> _profile;
    readonly TerrainGain.Options _opt = new TerrainGain.Options();
    readonly double _step;
    readonly Dictionary<string, double[]> _cache = new Dictionary<string, double[]>();

    /// <param name="profile">Profilo del terreno per azimut, null = terreno spento.</param>
    public NecAntenna(List<NecLobe> lobes, Func<double, TerrainProfile> profile, int ground, double stepDeg)
    {
        _lobes = lobes; _profile = profile; _step = Math.Max(1, stepDeg);
        if (ground != 0) { _opt.EpsLand = AntModels.GroundEps[ground]; _opt.SigmaLand = AntModels.GroundSigma[ground]; }
    }

    static double Diff(double a, double b) { double d = Math.Abs(a - b) % 360; return Math.Min(d, 360 - d); }

    /// <summary>Il lobo della banda con l'azimut più vicino; null se per quella banda non c'è.</summary>
    public NecLobe Lobe(double freqMHz, double azDeg) =>
        _lobes.Where(n => Math.Abs(Math.Log(freqMHz / PropTable.BandMHz[n.Band])) < 0.12).OrderBy(n => double.IsNaN(n.AzDeg) ? 0 : Diff(n.AzDeg, azDeg)).FirstOrDefault();

    /// <summary>Guadagni per elevazione 0-90 a passi di 0,25 gradi; null se la banda non ha un lobo.</summary>
    public double[] Pattern(double freqMHz, double azDeg)
    {
        int az = ((int)(Math.Round(azDeg / _step) * _step) % 360 + 360) % 360;
        var n = Lobe(freqMHz, azDeg);
        if (n == null) return null;
        bool exact = !double.IsNaN(n.AzDeg) && Diff(n.AzDeg, azDeg) <= 5;
        string key = n.File + "|" + (exact ? "=" : az.ToString(CultureInfo.InvariantCulture));
        lock (_cache) if (_cache.TryGetValue(key, out var c)) return c;
        double[] g;
        if (!exact && _profile != null && n.HasFree && _profile(az) is TerrainProfile p) g = TerrainGain.Compute(p, n.FreqMHz, n.Field(), n.HeightM, _opt, n.Vertical).Gain;
        else
        {
            var src = exact || n.Flat.All(double.IsNaN) ? n.Real : n.Flat;
            g = Enumerable.Range(0, 361).Select(q => NecLobe.At(n.El, src, q * 0.25)).Select(v => double.IsNaN(v) ? -40 : v).ToArray();
        }
        g = g.Select(v => Math.Max(-40, v)).ToArray();
        lock (_cache) _cache[key] = g;
        return g;
    }

    public double GainDb(double freqMHz, double elevRad, double azimuthRad)
    {
        var g = Pattern(freqMHz, azimuthRad * 180 / Math.PI);
        if (g == null) return 0;
        double x = Math.Max(0, Math.Min(90, elevRad * 180 / Math.PI)) * 4;
        int i = Math.Min(359, (int)x);
        return g[i] + (g[i + 1] - g[i]) * (x - i);
    }

    public static (double El, double Gain) FirstLobe(double[] g)
    {
        double gmax = g.Max();
        for (int q = 1; q < 360; q++) if (g[q] >= g[q - 1] && g[q] > g[q + 1] && g[q] >= gmax - 3) return (q * 0.25, g[q]);
        return (Array.IndexOf(g, gmax) * 0.25, gmax);
    }
}
