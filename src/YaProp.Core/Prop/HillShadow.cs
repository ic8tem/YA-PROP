// L'ombra vera di un monte vicino (segnalazione di IC8TEM, 23/12/2026: «c'è ancora una zona di africa che non ascolto di frequente»).
// La lama di coltello vale per una cresta sottile in aria libera; un'antenna bassa davanti a un pendio, con una cima larga, perde molto
// di più, perché l'onda striscia sul terreno, che ne annulla il campo. Qui il campo si porta avanti sul profilo con l'equazione
// parabolica (Fourier a passi, ad angolo largo; campo nullo sul suolo), poi si legge l'angolo d'uscita. (Claude, 23/12/2026)
// Limiti: solo il piano verticale (niente giri attorno al monte), suolo riflettente come per l'onda orizzontale o verticale radente.
using System.Numerics;
using System.Collections.Concurrent;

namespace YaProp.Core.Prop;

public static class HillShadow
{
    /// <summary>Sotto questo orizzonte (gradi) il calcolo non serve.</summary>
    public const double MinHorizon = 3;
    const int NEl = 361;

    /// <summary>Campo (dB rispetto allo spazio libero) e perdita rispetto alla stessa antenna in pianura, per elevazione a passi di 0,25°.</summary>
    public sealed class Result { public double Horizon; public double[] Field = new double[NEl], Loss = new double[NEl]; }

    static readonly ConcurrentDictionary<string, Lazy<Result>> _cache = new ConcurrentDictionary<string, Lazy<Result>>();

    /// <summary>null se verso quell'azimut non c'è un monte vicino. key = sito e azimut, per riusare il calcolo.</summary>
    public static Result Get(string key, Func<TerrainProfile> profile, double fMHz, double heightM)
    {
        if (_cache.Count > 4000) _cache.Clear();
        double h = Math.Round(Math.Max(0.5, heightM), 1);
        return _cache.GetOrAdd(FormattableString.Invariant($"{key}|{fMHz:0.0}|{h}"), _ => new Lazy<Result>(() => Compute(profile(), fMHz, h))).Value;
    }

    /// <summary>Fattore del suolo piatto, al suo inviluppo: dopo il primo massimo resta +6 dB, così gli zeri non entrano nel confronto.</summary>
    static double Flat(double k, double h, double sinEl) { double x = k * h * sinEl; return 2 * (x >= Math.PI / 2 ? 1 : Math.Sin(x)); }

    public static Result Compute(TerrainProfile p, double fMHz, double heightM)
    {
        if (p == null) return null;
        double lam = 299.792458 / fMHz, k = 2 * Math.PI / lam;
        double hs = Math.Max(heightM, 0.05 * lam);   // sorgente a terra: conta il rapporto con la pianura, che resta finito
        double g0 = p.H[0], om = -90, top = g0, low = g0; int io = 0;
        for (int i = 1; i < p.D.Length; i++)
        {
            double a = Math.Atan2(p.H[i] - g0 - heightM, p.D[i]) * 180 / Math.PI;
            if (a > om) { om = a; io = i; }
        }
        if (om < MinHorizon) return null;
        // si va avanti fin dove il terreno può ancora coprire: l'ultimo punto più alto di metà della cima
        for (int i = 1; i < p.D.Length; i++) { top = Math.Max(top, p.H[i]); low = Math.Min(low, p.H[i]); }
        int last = io; for (int i = io; i < p.D.Length; i++) if (p.H[i] - g0 > (top - g0) / 2) last = i;
        double end = Math.Min(p.D[p.D.Length - 1], p.D[last] + Math.Max(300, 10 * lam));

        double dz = lam / 8, dx = lam / 3; int n = 1024; while (n * dz < Math.Max(200 * lam, 2 * (top - low) + 1.2 * end)) n *= 2;
        double bottom = low - 2 * lam, zs = g0 + hs - bottom, zi = g0 - hs - bottom, wd = 0.28 * lam;
        var u = new Complex[n]; var free = new Complex[n];
        for (int i = 0; i < n; i++)
        {
            double z = i * dz, a = (z - zs) / wd, b = (z - zi) / wd;
            double d = Math.Exp(-a * a);
            free[i] = d; u[i] = z + bottom <= g0 ? 0 : d - Math.Exp(-b * b);
        }
        var fft = new Fft(n);
        fft.Run(free, false);
        var prop = new Complex[n]; var abs = new double[n]; int m = n / 5;
        for (int i = 0; i < n; i++)
        {
            double kz = 2 * Math.PI * (i < n / 2 ? i : i - n) / (n * dz), q = k * k - kz * kz;
            prop[i] = (q >= 0 ? new Complex(Math.Cos(dx * Math.Sqrt(q)), Math.Sin(dx * Math.Sqrt(q))) : new Complex(Math.Exp(-dx * Math.Sqrt(-q)), 0)) / n;
            abs[i] = i < n - m ? 1 : Math.Pow(Math.Cos(Math.PI / 2 * (i - n + m) / m), 0.25);
        }
        int seg = 0;
        for (double x = dx; x <= end; x += dx)
        {
            fft.Run(u, false); for (int i = 0; i < n; i++) u[i] *= prop[i]; fft.Run(u, true);
            while (seg + 2 < p.D.Length && p.D[seg + 1] < x) seg++;
            double g = p.H[seg] + (p.H[seg + 1] - p.H[seg]) * (x - p.D[seg]) / (p.D[seg + 1] - p.D[seg]);
            int cut = Math.Min(n - 1, (int)Math.Floor((g - bottom) / dz));
            for (int i = 0; i <= cut; i++) u[i] = 0;
            for (int i = n - m; i < n; i++) u[i] *= abs[i];
        }
        fft.Run(u, false);
        var r = new Result { Horizon = om }; var pw = new double[NEl];
        for (int q = 0; q < NEl; q++)
        {
            double j = Math.Min(n / 2 - 2, Math.Sin(q * 0.25 * Math.PI / 180) * n * dz / lam); int i = (int)j; double f = j - i;
            double a = u[i].Magnitude * (1 - f) + u[i + 1].Magnitude * f, b = free[i].Magnitude * (1 - f) + free[i + 1].Magnitude * f;
            pw[q] = a * a / Math.Max(1e-30, b * b);
        }
        for (int q = 0; q < NEl; q++)
        {
            // media su ±1,5 gradi: le frange fini dipendono da dettagli del terreno che il modello delle quote non ha
            double s = 0; int c = 0; for (int i = Math.Max(0, q - 6); i <= Math.Min(NEl - 1, q + 6); i++) { s += pw[i]; c++; }
            r.Field[q] = 10 * Math.Log10(Math.Max(1e-8, s / c));
            // oltre i 60 gradi il passo d'onda non è più affidabile, e lì il monte non copre
            double el = q * 0.25, fl = 20 * Math.Log10(Math.Max(1e-4, Flat(k, hs, Math.Sin(Math.Max(0.5, el) * Math.PI / 180))));
            r.Loss[q] = el > om + 25 ? 0 : Math.Max(0, fl - r.Field[q]) * Math.Min(1, (om + 25 - el) / 15);
        }
        return r;
    }

    /// <summary>Quanto conta questo calcolo a quell'angolo: tutto sotto l'orizzonte, niente 6 gradi sopra.</summary>
    public static double Weight(double elDeg, double horizon) => Math.Max(0, Math.Min(1, 1 - (elDeg - horizon) / 6));

    /// <summary>FFT in posto a radice 2, senza normalizzazione.</summary>
    sealed class Fft
    {
        readonly int _n; readonly int[] _rev; readonly double[] _c, _s;
        public Fft(int n)
        {
            _n = n; _rev = new int[n]; _c = new double[n / 2]; _s = new double[n / 2];
            for (int i = 1; i < n; i++) _rev[i] = (_rev[i >> 1] >> 1) | ((i & 1) == 1 ? n >> 1 : 0);
            for (int i = 0; i < n / 2; i++) { _c[i] = Math.Cos(2 * Math.PI * i / n); _s[i] = -Math.Sin(2 * Math.PI * i / n); }
        }
        public void Run(Complex[] a, bool inverse)
        {
            for (int i = 0; i < _n; i++) if (i < _rev[i]) { var t = a[i]; a[i] = a[_rev[i]]; a[_rev[i]] = t; }
            for (int len = 2; len <= _n; len <<= 1)
            {
                int half = len >> 1, st = _n / len;
                for (int i = 0; i < _n; i += len)
                    for (int j = 0, w = 0; j < half; j++, w += st)
                    {
                        double wr = _c[w], wi = inverse ? -_s[w] : _s[w]; var x = a[i + j]; var y = a[i + j + half];
                        double yr = y.Real * wr - y.Imaginary * wi, yi = y.Real * wi + y.Imaginary * wr;
                        a[i + j] = new Complex(x.Real + yr, x.Imaginary + yi); a[i + j + half] = new Complex(x.Real - yr, x.Imaginary - yi);
                    }
            }
        }
    }
}
