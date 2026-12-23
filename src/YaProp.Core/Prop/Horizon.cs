// L'orizzonte a 360 gradi visto dall'antenna (richiesta di IC8TEM, 22/12/2026): per ogni grado di azimut l'angolo sotto cui il terreno
// copre il cielo e la distanza dell'ostacolo, fino a 100 km. Vicino si usa Copernicus GLO-30, oltre i 5 km GLO-90, con la curvatura
// terrestre (raggio 4/3, come per le onde radio). I monti oltre i 5 km del profilo entrano nella previsione come lama di coltello.
using System.Globalization;

namespace YaProp.Core.Prop;

public sealed class HorizonData
{
    public const double FarKm = 100, NearM = 5000;
    /// <summary>Per ogni grado: ostacolo più alto entro i 5 km e oltre (quota sopra la base meno la curvatura, e distanza in metri).</summary>
    public readonly double[] NearZ = new double[360], NearD = new double[360], FarZ = new double[360], FarD = new double[360];
    public double Base;
    public LatLon Pos; public double SiteM = double.NaN;

    static double Ang(double z, double d, double heightM) => Math.Atan2(z - heightM, d) * 180 / Math.PI;
    public double NearAngle(int az, double heightM) => Ang(NearZ[az], NearD[az], heightM);
    public double FarAngle(int az, double heightM) => Ang(FarZ[az], FarD[az], heightM);
    /// <summary>Angolo dell'orizzonte (gradi) e distanza dell'ostacolo (m) verso l'azimut, per un'antenna alta heightM sul suolo.</summary>
    public (double Angle, double Dist) At(double azDeg, double heightM)
    {
        int az = ((int)Math.Round(azDeg) % 360 + 360) % 360;
        double n = NearAngle(az, heightM), f = FarAngle(az, heightM);
        return f > n ? (f, FarD[az]) : (n, NearD[az]);
    }

    /// <summary>Attenuazione (dB, positiva) di un segnale che arriva a elDeg sopra un ostacolo visto sotto obstDeg a distM metri.</summary>
    public static double LossDb(double obstDeg, double distM, double elDeg, double fMHz)
    {
        double nu = (obstDeg - elDeg) * Math.PI / 180 * Math.Sqrt(2 * distM / (299.792458 / fMHz));
        return -20 * Math.Log10(Math.Min(1, Math.Max(1e-3, TerrainGain.KnifeEdge(nu))));
    }

    /// <summary>
    /// Perdita (dB, positiva) a 0-90 gradi di elevazione, passi di 0,25: il monte vicino con l'ombra vera (HillShadow), quello lontano,
    /// se sporge di più, come lama di coltello.
    /// </summary>
    public double[] LossCurve(int az, double heightM, double fMHz)
    {
        double n = NearAngle(az, heightM), f = FarAngle(az, heightM);
        var hill = n < HillShadow.MinHorizon ? null : HillShadow.Get(TerrainProfile.SiteKey(Pos, az, SiteM), () => TerrainProfile.Site(Pos, az, SiteM), fMHz, heightM);
        var r = new double[361];
        for (int q = 0; q < r.Length; q++)
        {
            r[q] = hill != null ? hill.Loss[q] : f > n ? 0 : LossDb(n, NearD[az], q * 0.25, fMHz);
            if (f > n) r[q] += LossDb(f, FarD[az], q * 0.25, fMHz);
        }
        return r;
    }

    static HorizonData _last; static string _key = "";
    static readonly object _lock = new object();
    static string Key(LatLon p, double siteM) => p.Lat.ToString("R", CultureInfo.InvariantCulture) + "|" + p.Lon.ToString("R", CultureInfo.InvariantCulture) + "|" + siteM.ToString(CultureInfo.InvariantCulture);

    /// <summary>L'orizzonte già calcolato per quel posto; null se non c'è (la previsione allora si ferma ai 5 km).</summary>
    public static HorizonData Cached(LatLon p, double siteM) { lock (_lock) return Key(p, siteM) == _key ? _last : null; }

    /// <summary>Scarica quello che manca e calcola. Le quote dei 5 km (GLO-30) devono essere già pronte.</summary>
    public static async Task<HorizonData> PrepareAsync(HttpClient http, LatLon p, double siteM, CancellationToken ct)
    {
        var c = Cached(p, siteM);
        if (c != null) return c;
        await Glo30.PrepareAsync(http, p, FarKm, ct, true);
        c = await Task.Run(() => Compute(p, siteM), ct);
        lock (_lock) { _last = c; _key = Key(p, siteM); }
        return c;
    }

    static HorizonData Compute(LatLon pos, double siteM)
    {
        var r = new HorizonData { Pos = pos, SiteM = siteM, Base = TerrainProfile.Sample(pos, 0, 20, 20, siteM).BaseHeight };
        double k2 = 2 * 4.0 / 3 * Geo.EarthKm * 1000;
        Parallel.For(0, 360, az =>
        {
            // l'ostacolo che copre di più, guardato dal suolo: con l'antenna alta l'angolo si ricalcola su quello stesso punto
            void Scan(double from, double to, double step, bool coarse, out double bz, out double bd)
            {
                double best = double.NegativeInfinity; bz = -from * from / k2 - r.Base; bd = from;
                for (double d = from; d <= to; d += step)
                {
                    var q = Geo.Destination(pos, az, d / 1000);
                    var t = Glo30.Cached(q.Lat, q.Lon, coarse);
                    double h = t == null ? 0 : t.Height(q.Lat, q.Lon);
                    if (double.IsNaN(h) || h < 0) h = 0;
                    double z = h - r.Base - d * d / k2, a = (z - 10) / d;
                    if (a > best) { best = a; bz = z; bd = d; }
                }
            }
            Scan(20, NearM, 20, false, out r.NearZ[az], out r.NearD[az]);
            Scan(NearM, FarKm * 1000, 90, true, out r.FarZ[az], out r.FarD[az]);
        });
        return r;
    }
}

/// <summary>
/// Un'antenna senza calcolo del terreno (isotropa, file VOACAP, banda senza lobo di YA-NEC) dietro l'orizzonte vero: al suo guadagno si
/// toglie la perdita dell'ostacolo. Prima, con «Terreno reale» acceso, queste antenne vedevano un orizzonte libero e la mappa dava aperte
/// direzioni chiuse da un monte (segnalato da IC8TEM il 23/12/2026).
/// </summary>
public sealed class HorizonAntenna : IVoaAntenna
{
    public readonly IVoaAntenna Inner;
    readonly HorizonData _h; readonly double _heightM;
    readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), double[]> _cache = new System.Collections.Concurrent.ConcurrentDictionary<(int, int), double[]>();

    public HorizonAntenna(IVoaAntenna inner, HorizonData h, double heightM) { Inner = inner ?? IsotropicAntenna.Instance; _h = h; _heightM = Math.Max(0.5, heightM); }

    public double GainDb(double freqMHz, double elevRad, double azimuthRad)
    {
        int az = ((int)Math.Round(azimuthRad * 90 / Math.PI) * 2 % 360 + 360) % 360;   // ogni 2 gradi
        var loss = _cache.GetOrAdd(((int)Math.Round(freqMHz * 100), az), _ => _h.LossCurve(az, _heightM, freqMHz));
        double x = Math.Max(0, Math.Min(90, elevRad * 180 / Math.PI)) * 4; int k = Math.Min(359, (int)x);
        return Inner.GainDb(freqMHz, elevRad, azimuthRad) - (loss[k] + (loss[k + 1] - loss[k]) * (x - k));
    }
}

/// <summary>Quello che serve al disegno dell'orizzonte: angoli e, per ogni zona del mondo, quanto l'orizzonte toglie agli angoli d'arrivo.</summary>
public sealed class HorizonView
{
    public sealed class Zone
    {
        public string Name = "", Short = "";
        public double Az, Angle, DistM, ElLo = double.NaN, ElHi = double.NaN, Loss = double.NaN;
    }

    public HorizonData Data;
    public int Band;
    public double HeightM;
    public string Error = "", Warning = "";
    public readonly List<Zone> Zones = new List<Zone>();

    public static async Task<HorizonView> ComputeAsync(AppState st, int band, CancellationToken ct)
    {
        var s = st.Prop.Clone();
        var v = new HorizonView { Band = band, HeightM = Math.Max(0.5, s.BandAnt(band).Height) };
        var pos = PropForecast.TerrainPos(s, st.Home);
        if ((s.TerrainLoc ?? "").Trim().Length < 8) v.Warning = L.T("⚠ Scrivi il locatore preciso dell'antenna, a 8 o 10 caratteri: con 6 il punto può cadere a chilometri di distanza, anche in mare.");
        try
        {
            Glo30.Folder = Settings.DataDir;
            await Glo30.PrepareAsync(st.Http, pos, 6, ct);
            v.Data = await HorizonData.PrepareAsync(st.Http, pos, s.TerrainSite, ct);
        }
        catch (Exception ex) { v.Error = L.F("⚠ terreno non disponibile ({0})", ex.Message); return v; }
        // angoli d'arrivo del mese per ogni zona, sulla banda: i collegamenti che VOACAP dà almeno al 10%, pesati con l'affidabilità
        double ssn = st.CurrentSsn(s, out var src), f = PropTable.BandMHz[band];
        s.Terrain = false; s.LongPath = false; s.Nowcast = false;
        var iso = s.Clone(); iso.AntModel = AntModels.Iso; iso.BandAnts = new string[PropTable.BandNames.Length]; iso.AntHeight = v.HeightM; iso.Reverse = false;
        var isoHill = iso.Clone(); isoHill.Terrain = true;
        var now = DateTime.UtcNow;
        var res = new Zone[WorldZones.Names.Length];
        await Task.Run(() => Parallel.For(0, res.Length, new ParallelOptions { CancellationToken = ct }, z =>
        {
            var p = WorldZones.Points[z][0];
            double az = Geo.Azimuth(pos, p);
            var (ang, dist) = v.Data.At(az, v.HeightM);
            var o = new Zone { Name = L.T(WorldZones.Names[z]), Short = L.T(WorldZones.Short[z]), Az = az, Angle = ang, DistM = dist };
            var t = PropForecast.Compute(st.Home, p, "", s, ssn, src, null, now, new List<SpotItem>());
            var els = new List<(double el, double w)>();
            for (int h = 0; h < 24 && t.Error == ""; h++) { var c = t.Cells[h, band]; if (c != null && c.Valid && c.Rel >= 0.1) els.Add((c.Elev, c.Rel)); }
            if (els.Count > 0)
            {
                o.ElLo = els.Min(e => e.el); o.ElHi = els.Max(e => e.el);
                double sw = els.Sum(e => e.w);
                var loss = v.Data.LossCurve(((int)Math.Round(az) % 360 + 360) % 360, v.HeightM, f);
                o.Loss = -10 * Math.Log10(els.Sum(e => e.w * Math.Pow(10, -loss[Math.Max(0, Math.Min(360, (int)Math.Round(e.el * 4)))] / 10)) / sw);
                if (Geo.DistKm(pos, p) > 7000)
                {
                    // oltre i 7000 km l'angolo di VOACAP è solo indicativo: vale la differenza fra la previsione col monte e senza
                    var a = PropForecast.Compute(st.Home, p, "", iso, ssn, src, null, now, new List<SpotItem>()); var b = PropForecast.Compute(st.Home, p, "", isoHill, ssn, src, null, now, new List<SpotItem>());
                    double w = 0, sum = 0;
                    for (int h = 0; h < 24 && a.Error == "" && b.Error == ""; h++) { var c = a.Cells[h, band]; if (c.Rel >= 0.1) { w += c.Rel; sum += c.Rel * Math.Max(0, c.Snr - b.Cells[h, band].Snr); } }
                    if (w > 0) o.Loss = sum / w;
                }
            }
            res[z] = o;
        }), ct);
        v.Zones.AddRange(res);
        return v;
    }
}

public static class HorizonRenderer
{
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    const uint ColNear = 0xFF8A6A3B, ColMid = 0xFFB9A27A, ColFar = 0xFFD9CDB4, ColSea = 0xFF6FA8D6;

    static uint LossColor(double db, bool dark) => dark ? (db < 1 ? 0xFF4ADE80 : db < 3 ? 0xFFFACC15 : db < 6 ? 0xFFFB923C : 0xFFF87171) : db < 1 ? 0xFF1B7F3A : db < 3 ? 0xFF8A6D00 : db < 6 ? 0xFFD35400 : 0xFFC0392B;

    public static void Draw(ICanvas g, HorizonView v, bool busy, Theme th, double w, double h)
    {
        g.FillRect(0, 0, w, h, th.Page);
        if (v == null || v.Error != "")
        {
            g.DrawText(v == null || busy ? L.T("Calcolo dell'orizzonte… (la prima volta si scaricano le quote Copernicus fino a 100 km)") : v.Error, 14, 14, 12, v == null || busy ? th.Muted : 0xFFC0392B);
            return;
        }
        double x0 = 46, x1 = w - 16, y = 8;
        g.DrawText(L.F("Orizzonte dall'antenna: quota {0:0} m, antenna a {1:0.#} m, {2}", v.Data.Base, v.HeightM, PropTable.BandNames[v.Band]) + (busy ? "  ·  " + L.T("aggiornamento…") : ""), 14, y, 12, th.Text, true);
        y += 19;
        if (v.Warning != "") { g.DrawText(v.Warning, 14, y, 11, 0xFFC0392B); y += 17; }

        // --- panorama: azimut 0-360, angolo in verticale
        var a = Enumerable.Range(0, 360).Select(i => v.Data.At(i, v.HeightM)).ToArray();
        double top = Math.Max(5, Math.Ceiling((a.Max(p => p.Angle) + 1) / 5) * 5), bot = Math.Min(-1, Math.Floor(a.Min(p => p.Angle)));
        const double row = 17;
        double tableH = (v.Zones.Count + 1) * row + 40, ph = Math.Max(110, h - y - tableH - 54), py0 = y + 16, py1 = py0 + ph;
        double X(double az) => x0 + (x1 - x0) * az / 360;
        double Y(double el) => py1 - ph * (el - bot) / (top - bot);
        g.FillRect(x0, py0, x1 - x0, ph, th.Panel);
        for (int i = 0; i < 360; i++)
        {
            var (e1, d1) = a[i]; double e2 = a[(i + 1) % 360].Angle;
            uint c = d1 <= HorizonData.NearM ? ColNear : d1 <= 25000 ? ColMid : ColFar;
            if (e1 <= 0.1 && e2 <= 0.1) c = ColSea;
            g.FillPolygon(new[] { new P2(X(i), Y(e1)), new P2(X(i + 1) + 0.4, Y(e2)), new P2(X(i + 1) + 0.4, py1), new P2(X(i), py1) }, c);
        }
        double step = top - bot > 40 ? 10 : top - bot > 15 ? 5 : top - bot > 8 ? 2 : 1;
        for (double e = Math.Ceiling(bot / step) * step + 0.0; e <= top; e += step)
        {
            g.DrawPolyline(new[] { new P2(x0, Y(e)), new P2(x1, Y(e)) }, Theme.WithAlpha(th.Muted, (byte)(Math.Abs(e) < 1e-6 ? 200 : 70)), 1);
            var t = (Math.Abs(e) < 1e-6 ? "0" : e.ToString("0", Ci)) + "°"; g.DrawText(t, x0 - 6 - g.MeasureText(t, 10).X, Y(e) - 7, 10, th.Muted);
        }
        for (int az = 0; az <= 360; az += 30)
        {
            g.DrawPolyline(new[] { new P2(X(az), py1), new P2(X(az), py1 + 4) }, th.Muted, 1);
            var t = az % 90 == 0 ? new[] { "N", "E", "S", "W", "N" }[az / 90] : az + "°"; g.DrawText(t, X(az) - g.MeasureText(t, 10, az % 90 == 0).X / 2, py1 + 4, 10, az % 90 == 0 ? th.Text : th.Muted, az % 90 == 0);
        }
        // zone del mondo sopra il panorama, su due righe se si toccano
        double endA = -1, endB = -1;
        foreach (var z in v.Zones.OrderBy(z => z.Az))
        {
            double tw = g.MeasureText(z.Short, 10, true).X, tx = Math.Max(x0, Math.Min(x1 - tw, X(z.Az) - tw / 2)), ty;
            if (tx > endA + 4) { ty = py0 - 14; endA = tx + tw; } else if (tx > endB + 4) { ty = py0 + 2; endB = tx + tw; } else continue;
            uint c = double.IsNaN(z.Loss) ? th.Muted : LossColor(z.Loss, th.Dark);
            g.DrawPolyline(new[] { new P2(X(z.Az), ty + 13), new P2(X(z.Az), Math.Max(ty + 13, Y(z.Angle))) }, Theme.WithAlpha(c, 160), 1, true);
            g.DrawText(z.Short, tx, ty, 10, c, true);
        }

        // --- legenda
        double lx = x0, ly = py1 + 20;
        void Leg(uint c, string t) { g.FillRect(lx, ly + 3, 14, 8, c); g.DrawText(t, lx + 18, ly, 10, th.Muted); lx += 18 + g.MeasureText(t, 10).X + 14; }
        Leg(ColNear, L.T("entro 5 km")); Leg(ColMid, "5-25 km"); Leg(ColFar, "25-100 km"); Leg(ColSea, L.T("libero (mare o pianura)"));

        // --- tabella per zona
        y = ly + 20;
        double[] cx = { 14, 14 + (w - 28) * 0.34, 14 + (w - 28) * 0.45, 14 + (w - 28) * 0.66, 14 + (w - 28) * 0.86 };
        string[] head = { L.T("Zona"), L.T("Azimut"), L.T("Orizzonte"), L.F("Angoli d'arrivo in {0}", PropTable.BandNames[v.Band]), L.T("Perdita") };
        for (int i = 0; i < head.Length; i++) g.DrawText(head[i], cx[i], y, 11, th.Text, true);
        y += row;
        foreach (var z in v.Zones)
        {
            g.DrawText(z.Name, cx[0], y, 11, th.Text);
            g.DrawText(z.Az.ToString("0", Ci) + "°", cx[1], y, 11, th.Text);
            g.DrawText(z.Angle <= 0.1 ? L.T("libero") : z.Angle.ToString("0.0", Ci) + "°  (" + (z.DistM / 1000).ToString(z.DistM < 10000 ? "0.0" : "0", Ci) + " km)", cx[2], y, 11, th.Text);
            g.DrawText(double.IsNaN(z.ElLo) ? L.T("banda chiusa") : z.ElLo.ToString("0", Ci) + "-" + z.ElHi.ToString("0", Ci) + "°", cx[3], y, 11, double.IsNaN(z.ElLo) ? th.Muted : th.Text);
            if (!double.IsNaN(z.Loss)) g.DrawText(z.Loss < 0.5 ? "0 dB" : "-" + z.Loss.ToString("0", Ci) + " dB", cx[4], y, 11, LossColor(z.Loss, th.Dark), true);
            y += row;
        }
        g.DrawText(L.T("Angoli previsti da VOACAP nelle 24 ore, via corta. Perdita = quanto l'orizzonte toglie a quegli angoli; case e alberi vicini possono non esserci."), 14, y + 2, 10, th.Muted);
    }
}
