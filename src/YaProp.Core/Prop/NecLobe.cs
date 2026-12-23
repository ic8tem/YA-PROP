// Lobi calcolati con YA-NEC (linguetta Terreno reale, "Esporta CSV"): diagramma verticale vero del modello NEC, da usare come antenna.
// Il file porta tre curve per elevazione da 0 a 180 gradi (oltre 90 = all'indietro): sul terreno reale, sul suolo piatto e in spazio libero.
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace YaProp.Core.Prop;

/// <summary>
/// Diagramma intero di un'antenna, dal pulsante «Esporta per YA-PROP» di YA-NEC: campo complesso (theta e phi) in spazio libero per tutte le
/// direzioni, con la fase riferita al centro dell'antenna. L'azimut è relativo a una direzione
/// comune a tutte le bande dell'antenna (0 = il massimo sulla banda da cui si è esportato, in senso orario).
/// </summary>
public sealed class NecPattern
{
    public const string Head = "# YA-NEC per YA-PROP";
    /// <summary>Falso = modello in spazio libero: l'altezza è quella scritta in «La mia stazione».</summary>
    public bool OnGround = true;
    int _na, _ne; double _da, _de, _e0;
    Complex[,] _t, _p;
    /// <summary>Azimut del massimo ad angoli bassi: sulle armoniche i lobi non stanno dove stanno sulla fondamentale. Serve all'antenna girevole.</summary>
    public double BestAz { get; private set; }
    /// <summary>Quota della potenza orizzontale, per dire all'utente che antenna è.</summary>
    public double HorShare { get; private set; }

    public static NecPattern Read(List<double[]> rows)
    {
        var az = rows.Select(r => r[0]).Distinct().OrderBy(x => x).ToArray(); var el = rows.Select(r => r[1]).Distinct().OrderBy(x => x).ToArray();
        if (az.Length < 8 || el.Length < 19 || az.Length * el.Length != rows.Count || az[0] != 0 || el[0] > -89 || el[el.Length - 1] < 89) return null;
        var p = new NecPattern { _na = az.Length, _ne = el.Length, _da = 360.0 / az.Length, _de = (el[el.Length - 1] - el[0]) / (el.Length - 1), _e0 = el[0], _t = new Complex[az.Length, el.Length], _p = new Complex[az.Length, el.Length] };
        double h = 0, all = 0;
        foreach (var r in rows)
        {
            int i = (int)Math.Round(r[0] / p._da), j = (int)Math.Round((r[1] - p._e0) / p._de);
            if (i < 0 || i >= p._na || j < 0 || j >= p._ne) return null;
            p._t[i, j] = new Complex(r[2], r[3]); p._p[i, j] = new Complex(r[4], r[5]);
            double w = Math.Cos(r[1] * Math.PI / 180), v = w * (r[2] * r[2] + r[3] * r[3]), o = w * (r[4] * r[4] + r[5] * r[5]);
            h += o; all += o + v;
        }
        if (!(all > 0)) return null;
        p.HorShare = h / all;
        double top = 0;
        for (int i = 0; i < p._na; i++)
        {
            double s = 0; for (double e = 5; e <= 40; e += 5) { double t = p.At(i * p._da, e, true).Magnitude, f = p.At(i * p._da, e, false).Magnitude; s += t * t + f * f; }
            if (s > top * 1.01) { top = s; p.BestAz = i * p._da; }
        }
        return p;
    }

    /// <summary>Campo verso l'azimut relativo e l'elevazione (gradi); oltre 90 = dall'altra parte dello zenit, dove i versori cambiano segno.</summary>
    public Complex At(double azRel, double elDeg, bool vert)
    {
        double s = 1;
        while (elDeg > 180) elDeg -= 360; while (elDeg < -180) elDeg += 360;
        if (elDeg > 90) { elDeg = 180 - elDeg; azRel += 180; s = -1; } else if (elDeg < -90) { elDeg = -180 - elDeg; azRel += 180; s = -1; }
        double x = ((azRel % 360 + 360) % 360) / _da, y = Math.Max(0, Math.Min(_ne - 1, (elDeg - _e0) / _de));
        int i = (int)x % _na, k = (i + 1) % _na, j = Math.Min(_ne - 2, (int)y); double u = x - Math.Floor(x), v = y - j;
        var a = vert ? _t : _p;
        return s * ((a[i, j] * (1 - u) + a[k, j] * u) * (1 - v) + (a[i, j + 1] * (1 - u) + a[k, j + 1] * u) * v);
    }

    /// <summary>Guadagno (dBi) per elevazione 0-90 a passi di 0,25 gradi sul profilo: le due polarizzazioni si riflettono in modo diverso e si sommano in potenza.</summary>
    public double[] Gain(TerrainProfile p, double fMHz, double azRel, double heightM, TerrainGain.Options o)
    {
        var h = TerrainGain.Compute(p, fMHz, e => At(azRel, e, false), heightM, o, false).Gain; var v = TerrainGain.Compute(p, fMHz, e => At(azRel, e, true), heightM, o, true).Gain;
        return h.Select((x, i) => 10 * Math.Log10(Math.Pow(10, x / 10) + Math.Pow(10, v[i] / 10))).ToArray();
    }
}

public sealed class NecLobe
{
    /// <summary>Diagramma intero (file «Esporta per YA-PROP»); null = una direzione sola (file «Esporta CSV»).</summary>
    public NecPattern Full;
    /// <summary>Name = nome dell'antenna, scritto da YA-NEC nel file o dato qui; vuoto nei file vecchi.</summary>
    public string File = "", Title = "", Name = "";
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
        if (lines.Count > 20 && lines[0].StartsWith(NecPattern.Head, StringComparison.OrdinalIgnoreCase)) return ParseFull(lines, out err);
        if (lines.Count < 20 || !lines[0].StartsWith("# YA-NEC terreno reale", StringComparison.OrdinalIgnoreCase)) { err = L.T("Non è un file di YA-NEC: serve quello di «Esporta per YA-PROP» o di «Esporta CSV» del Terreno reale."); return null; }
        var r = new NecLobe { Title = lines[0].Substring(1).Trim() };
        var f = Regex.Match(lines[0], @"([0-9]+(?:\.[0-9]+)?)\s*MHz"); var h = Regex.Match(lines[0], @"antenna\s+(-?[0-9]+(?:\.[0-9]+)?)\s*m"); var a = Regex.Match(lines[0], @"([0-9]+(?:\.[0-9]+)?)\s*°");
        if (!f.Success || !double.TryParse(f.Groups[1].Value, NumberStyles.Float, ci, out r.FreqMHz) || r.FreqMHz <= 0) { err = L.T("Nella prima riga manca la frequenza."); return null; }
        if (h.Success) r.HeightM = Math.Max(0, double.Parse(h.Groups[1].Value, ci));
        var nm = Regex.Match(lines[0], @";\s*nome:\s*([^;]+)"); if (nm.Success) r.Name = nm.Groups[1].Value.Trim();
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

    /// <summary>Riga dell'elenco: banda, nome, direzioni, polarizzazione, frequenza e altezza.</summary>
    public string Text => PropTable.BandNames[Band] + "  ·  " + (Name != "" ? Name : L.T("senza nome")) + "  ·  " +
        (Full != null ? L.T("tutte le direzioni") : double.IsNaN(AzDeg) ? "" : AzDeg.ToString("0", CultureInfo.InvariantCulture) + "°") + "  ·  " +
        (Full != null && Full.HorShare > 0.2 && Full.HorShare < 0.8 ? L.T("polarizzazione mista") : L.T(Vertical ? "Verticale" : "Orizzontale")) + "  ·  " +
        FreqMHz.ToString("0.###", CultureInfo.InvariantCulture) + " MHz" + (Full != null && !Full.OnGround ? "" : ", " + HeightM.ToString("0.#", CultureInfo.InvariantCulture) + " m");

    static NecLobe ParseFull(List<string> lines, out string err)
    {
        err = "";
        var ci = CultureInfo.InvariantCulture;
        string H(string k) { var l = lines.Take(12).FirstOrDefault(x => x.StartsWith("# " + k + ":", StringComparison.OrdinalIgnoreCase)); return l == null ? "" : l.Substring(k.Length + 3).Trim(); }
        var r = new NecLobe { Name = H("antenna") };
        if (!double.TryParse(H("MHz"), NumberStyles.Float, ci, out r.FreqMHz) || r.FreqMHz <= 0) { err = L.T("Nella prima riga manca la frequenza."); return null; }
        if (r.Band < 0) { err = L.F("{0} MHz non è in una banda fra i 160 e i 10 m.", r.FreqMHz.ToString("0.###", ci)); return null; }
        if (double.TryParse(H("altezza_m"), NumberStyles.Float, ci, out var h)) r.HeightM = Math.Max(0, h);
        var rows = new List<double[]>();
        foreach (var l in lines)
        {
            var p = l.Split(';');
            if (p.Length < 6 || l[0] == '#') continue;
            var v = new double[6]; bool ok = true;
            for (int i = 0; i < 6 && ok; i++) ok = double.TryParse(p[i], NumberStyles.Float, ci, out v[i]) && !double.IsNaN(v[i]) && !double.IsInfinity(v[i]);
            if (ok) rows.Add(v);
        }
        r.Full = NecPattern.Read(rows);
        if (r.Full == null) { err = L.T("Il diagramma nel file è incompleto."); return null; }
        r.Full.OnGround = !H("suolo").StartsWith("n", StringComparison.OrdinalIgnoreCase);
        r.Vertical = r.Full.HorShare < 0.5;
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
                            n.File = f; if (n.Full == null) n.Vertical = f.EndsWith(".V.csv", StringComparison.OrdinalIgnoreCase);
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
            if (n.Full != null)
            {
                // il diagramma intero vale per tutte le direzioni: prende il posto dei file della stessa antenna sulla stessa banda
                string b = PropTable.BandNames[n.Band];
                foreach (var f in All.Where(x => x.Band == n.Band && Same(x.Name, n.Name)).Select(x => x.File).ToList()) File.Delete(f);
                File.WriteAllText(Path.Combine(Folder, b + Slug(n.Name) + ".yaprop.csv"), txt);
                Changed();
                return "";
            }
            string az = double.IsNaN(n.AzDeg) ? "" : "_" + n.AzDeg.ToString("000", CultureInfo.InvariantCulture);
            string name = PropTable.BandNames[n.Band] + az + Slug(n.Name), other = Path.Combine(Folder, name + (vertical ? ".csv" : ".V.csv"));
            File.WriteAllText(Path.Combine(Folder, name + (vertical ? ".V.csv" : ".csv")), txt);
            if (File.Exists(other)) File.Delete(other);   // stessa banda e stesso azimut: quello nuovo prende il posto del vecchio
            Changed();
            return "";
        }
        catch (Exception ex) { return ex.Message; }
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static string Slug(string name) { var s = Regex.Replace(name ?? "", @"[^\p{L}\p{Nd}]+", "-").Trim('-'); return s == "" ? "" : "_" + (s.Length > 60 ? s.Substring(0, 60) : s); }

    /// <summary>Nomi delle antenne importate; "" = quelle senza nome.</summary>
    public static List<string> Names => All.Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x == "" ? 1 : 0).ThenBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();
    /// <summary>I lobi di un'antenna; se quel nome non c'è più, tutti.</summary>
    public static List<NecLobe> Of(string name) { var l = All.Where(n => Same(n.Name, name ?? "")).ToList(); return l.Count > 0 ? l : All; }

    /// <summary>Dà il nome all'antenna: si scrive nella copia del file.</summary>
    public static string Rename(NecLobe n, string name)
    {
        name = Regex.Replace(name ?? "", @"[;\r\n]+", " ").Trim();
        if (name == "" || name == n.Name) return "";
        try
        {
            var lines = File.ReadAllText(n.File).Split('\n').ToList();
            if (n.Full != null)
            {
                lines.RemoveAll(l => l.StartsWith("# antenna:", StringComparison.OrdinalIgnoreCase));
                lines.Insert(1, "# antenna: " + name);
            }
            else lines[0] = Regex.Replace(lines[0].TrimEnd(), @";\s*nome:[^;]*", "") + "; nome: " + name;
            string tmp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            File.WriteAllText(tmp, string.Join("\n", lines));
            var err = Import(tmp, n.Vertical);
            File.Delete(tmp);
            if (err == "" && All.All(x => x.File != n.File || !Same(x.Name, name)) && File.Exists(n.File)) File.Delete(n.File);
            Changed();
            return err;
        }
        catch (Exception ex) { return ex.Message; }
    }

    public static void Remove(NecLobe n) { try { File.Delete(n.File); } catch { } Changed(); }

    public static string Bands => string.Join(" ", All.Select(n => PropTable.BandNames[n.Band]).Distinct());
}

/// <summary>Testi comuni alle due interfacce.</summary>
public static class NecText
{
    public const string Help = "In YA-NEC calcola il modello e premi «Esporta per YA-PROP», nella fascia dei Diagrammi: il file porta il nome dell'antenna e il diagramma in tutte le direzioni. Un file per ogni banda; con lo stesso nome fanno un'antenna sola. Si possono importare anche i file di «Esporta CSV» del Terreno reale, che valgono per una direzione.";

    /// <summary>L'altezza è quella del modello NEC: la casella «altezza» non serve.</summary>
    public static bool FixedHeight(PropSettings p) => p.AntModel == AntModels.Nec && !p.PerBand && NecLobes.All.Count > 0 && NecLobes.Of(p.NecName).All(n => n.Full == null || n.Full.OnGround);

    /// <summary>"40m 20m · altezza del modello 8 m" sotto il menu dell'antenna.</summary>
    public static string Bands(PropSettings p)
    {
        var l = NecLobes.Of(p.NecName); if (l.Count == 0) return L.T("nessun lobo di YA-NEC importato");
        string t = string.Join(" ", l.Select(n => PropTable.BandNames[n.Band]).Distinct());
        var h = l.Where(n => n.Full == null || n.Full.OnGround).Select(n => n.HeightM).Distinct().ToList();
        return h.Count == 0 ? t : t + " · " + L.F("altezza del modello {0} m", string.Join("/", h.Select(x => x.ToString("0.#", CultureInfo.InvariantCulture))));
    }
}

/// <summary>Il menu «Antenna»: le antenne pronte e, al posto di «Lobi di YA-NEC», una voce col suo nome per ogni antenna importata.</summary>
public static class AntChoices
{
    public static string[] List()
    {
        var l = AntModels.Names.Take(AntModels.Nec).Select(L.T).ToList();
        var n = NecLobes.Names;
        l.AddRange(n.Count == 0 ? new[] { L.T(AntModels.Names[AntModels.Nec]) } : n.Select(x => x == "" ? L.T(AntModels.Names[AntModels.Nec]) : x));
        return l.ToArray();
    }

    public static int Index(PropSettings p) =>
        p.AntModel < AntModels.Nec ? p.AntModel : AntModels.Nec + Math.Max(0, NecLobes.Names.FindIndex(x => string.Equals(x, p.NecName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Sceglie la voce i; falso se era già quella.</summary>
    public static bool Set(PropSettings p, int i)
    {
        if (i < 0 || i == Index(p)) return false;
        p.AntModel = Math.Min(i, AntModels.Nec);
        var n = NecLobes.Names;
        if (i >= AntModels.Nec) p.NecName = i - AntModels.Nec < n.Count ? n[i - AntModels.Nec] : "";
        return true;
    }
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
    /// <summary>Antenna per le bande senza lobo (isotropa, dietro l'orizzonte se il terreno è acceso).</summary>
    public IVoaAntenna NoLobe;
    readonly bool _rot; readonly double _bearing, _height;
    readonly Dictionary<string, double[]> _cache = new Dictionary<string, double[]>();

    /// <param name="profile">Profilo del terreno per azimut, null = terreno spento.</param>
    public NecAntenna(List<NecLobe> lobes, Func<double, TerrainProfile> profile, int ground, double stepDeg, bool rotating = true, double bearingDeg = 0, double heightM = 10)
    {
        _rot = rotating; _bearing = bearingDeg; _height = heightM;
        _lobes = lobes; _profile = profile; _step = Math.Max(1, stepDeg);
        if (ground != 0) { _opt.EpsLand = AntModels.GroundEps[ground]; _opt.SigmaLand = AntModels.GroundSigma[ground]; }
    }

    /// <summary>Altezza del centro dell'antenna: quella del modello, o la mia se il modello è in spazio libero.</summary>
    public double Height(NecLobe n) => n.Full != null && !n.Full.OnGround ? Math.Max(0.5, _height) : n.HeightM;

    static readonly TerrainProfile FlatProfile = new TerrainProfile { D = new[] { 0.0, 5000 }, H = new double[2], Sea = new bool[2] };
    TerrainGain.Options FlatOptions => new TerrainGain.Options { EpsLand = _opt.EpsLand, SigmaLand = _opt.SigmaLand, Sea = false, Divergence = false, Diffraction = false };

    /// <summary>Lo stesso lobo sul suolo piatto, per il confronto.</summary>
    public double[] FlatPattern(NecLobe n, double azDeg) => n.Full == null ? Enumerable.Range(0, 361).Select(q => Math.Max(-40, NecLobe.At(n.El, n.Flat, q * 0.25))).ToArray()
        : n.Full.Gain(FlatProfile, n.FreqMHz, _rot ? n.Full.BestAz : azDeg - _bearing, Height(n), FlatOptions).Select(v => Math.Max(-40, v)).ToArray();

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
        if (n.Full != null)
        {
            // diagramma intero: rotativa = sempre il massimo verso la stazione; fissa = il guadagno vero di lato e dietro
            double rel = _rot ? n.Full.BestAz : az - _bearing;
            string fk = n.File + "|" + (_profile == null ? rel.ToString("0", CultureInfo.InvariantCulture) : az.ToString(CultureInfo.InvariantCulture));
            lock (_cache) if (_cache.TryGetValue(fk, out var c0)) return c0;
            var fg = n.Full.Gain((_profile == null ? null : _profile(az)) ?? FlatProfile, n.FreqMHz, rel, Height(n), _profile == null ? FlatOptions : _opt).Select(v => Math.Max(-40, v)).ToArray();
            lock (_cache) _cache[fk] = fg;
            return fg;
        }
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
        if (g == null) return NoLobe?.GainDb(freqMHz, elevRad, azimuthRad) ?? 0;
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
