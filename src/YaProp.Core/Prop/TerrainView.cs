// Finestra "Terreno e lobi", uguale nelle due versioni: il profilo Copernicus GLO-30 dall'antenna verso un azimut e, sotto, il lobo
// verticale su quel terreno contro il suolo piatto, con gli angoli d'arrivo previsti da VOACAP per la destinazione scelta.
using System.Globalization;

namespace YaProp.Core.Prop;

/// <summary>Quello che serve al disegno, calcolato in sottofondo.</summary>
public sealed class TerrainView
{
    public int Band;
    public double Az, HeightM, Horizon = double.NaN, DemSite = double.NaN;
    public string AntName = "", Error = "", Dest = "";
    public TerrainProfile Profile;
    /// <summary>Guadagni in dBi per elevazione 0-90 a passi di 0,25 gradi.</summary>
    public double[] Real, Flat;
    /// <summary>Peso di ogni grado d'elevazione (0-90) fra gli angoli con cui VOACAP collega la destinazione nelle 24 ore, massimo 1; null se non c'è.</summary>
    public double[] Angles;

    /// <summary>azDeg NaN = verso la destinazione (o nord). Le mattonelle si scaricano se mancano.</summary>
    public static async Task<TerrainView> ComputeAsync(AppState st, int band, double azDeg, CancellationToken ct)
    {
        var s = st.Prop.Clone();
        var v = new TerrainView { Band = band };
        var pos = PropForecast.TerrainPos(s, st.Home);
        double destAz = st.DestPos.HasValue ? (Geo.Azimuth(pos, st.DestPos.Value) + (s.LongPath ? 180 : 0)) % 360 : double.NaN;
        v.Az = !double.IsNaN(azDeg) ? ((azDeg % 360) + 360) % 360 : double.IsNaN(destAz) ? 0 : destAz;
        try
        {
            Glo30.Folder = Settings.DataDir;
            await Glo30.PrepareAsync(st.Http, pos, 6, ct);
            try { await HorizonData.PrepareAsync(st.Http, pos, s.TerrainSite, ct); } catch (Exception ex) when (!(ex is OperationCanceledException)) { ErrorLog.Write("orizzonte", ex); }
        }
        catch (Exception ex) { v.Error = L.F("⚠ terreno non disponibile ({0})", ex.Message); return v; }
        await Task.Run(() =>
        {
            v.Profile = TerrainProfile.Sample(pos, v.Az, 5000, 20, s.TerrainSite);
            v.DemSite = TerrainProfile.Sample(pos, v.Az, 20, 20).BaseHeight;
            double f = PropTable.BandMHz[band];
            var (m, h) = s.BandAnt(band);
            (s.AntRotating, s.AntBearing) = s.BandDir(band);   // s è già una copia
            s.Terrain = true;
            if (m == AntModels.Nec && NecLobes.Of(s.NecName).Any(n => n.Band == band))
            {
                var on = new NecAntenna(NecLobes.Of(s.NecName), a => TerrainProfile.Site(pos, a, s.TerrainSite), s.Ground, 1, s.AntRotating, s.AntBearing, s.AntHeight);
                var lobe = on.Lobe(f, v.Az);
                v.Real = on.Pattern(f, v.Az); v.HeightM = on.Height(lobe); v.AntName = lobe.Name != "" ? lobe.Name : lobe.Title;
                v.Flat = on.FlatPattern(lobe, v.Az);
            }
            else
            {
                bool model = AntModels.IsModel(m);
                if (!model) { m = AntModels.Dipole; h = Math.Max(1, s.AntHeight); }
                var res = PropForecast.Terrain(s, st.Home, m, h, 1).Pattern(f, v.Az);
                v.Real = res.Gain.Select(x => Math.Max(-40, x)).ToArray(); v.Horizon = res.Horizon; v.HeightM = h;
                v.Flat = new ModelAntenna(m, h, s.Ground).Pattern(f, s.AntRotating ? 0 : (int)Math.Round(((v.Az - s.AntBearing) % 360 + 360) % 360) % 360);
                v.AntName = AntModels.Describe(m, h) + (model ? "" : " (" + L.T("esempio: l'antenna scelta non ha un modello per il terreno") + ")");
            }
        }, ct);
        var t = st.PropResult;
        if (t != null && t.Error == "" && !double.IsNaN(destAz) && Math.Abs(((v.Az - destAz + 540) % 360) - 180) < 15)
        {
            var w = new double[91];
            for (int hr = 0; hr < 24; hr++)
            {
                var c = t.Cells[hr, band];
                if (c != null && c.Valid && c.Rel >= 0.1) w[(int)Math.Max(0, Math.Min(90, Math.Round(c.Elev)))] += c.Rel;
            }
            if (w.Max() > 0) { v.Angles = w.Select(x => x / w.Max()).ToArray(); v.Dest = st.DestName; }
        }
        return v;
    }
}

public static class TerrainRenderer
{
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    const uint ColReal = 0xFF1F6FD1, ColFlat = 0xFF8A94A3, ColLand = 0xFFB9A27A, ColSea = 0xFF6FA8D6, ColAng = 0xFFF3C77A;

    public static void Draw(ICanvas g, TerrainView v, bool busy, Theme th, double w, double h)
    {
        g.FillRect(0, 0, w, h, th.Page);
        if (v == null || v.Error != "")
        {
            g.DrawText(v == null || busy ? L.T("Calcolo del terreno… (la prima volta si scaricano le quote Copernicus della zona)") : v.Error, 14, 14, 12, v == null || busy ? th.Muted : 0xFFC0392B);
            return;
        }
        double x0 = 52, x1 = w - 16, y = 8;
        string site = L.F("quota {0:0} m", v.Profile.BaseHeight) + (Math.Abs(v.Profile.BaseHeight - v.DemSite) > 0.5 ? " " + L.F("(a mano; Copernicus {0:0} m)", v.DemSite) : "");
        g.DrawText(L.F("Profilo verso {0:0}°, {1}", v.Az, v.Profile.Source) + "  ·  " + site + (double.IsNaN(v.Horizon) ? "" : "  ·  " + L.F("orizzonte {0:0.0}°", v.Horizon)) + (busy ? "  ·  " + L.T("aggiornamento…") : ""), 14, y, 12, th.Text, true);
        y += 22;

        // --- profilo: 5 km
        double ph = Math.Max(90, h * 0.30), py1 = y + ph;
        var p = v.Profile;
        double top = Math.Max(p.H.Max(), p.BaseHeight + v.HeightM) + 5, len = p.D[p.D.Length - 1];
        double stepH = Nice(top / 4), stepD = 1000;
        double X(double d) => x0 + (x1 - x0) * d / len;
        double Y(double z) => py1 - (ph - 6) * z / top;
        for (double z = 0; z <= top; z += stepH) { Line(g, x0, Y(z), x1, Y(z), th.Line); Right(g, z.ToString("0", Ci), x0 - 6, Y(z) - 7, th.Muted); }
        for (int i = 0; i + 1 < p.D.Length; i++)
        {
            bool sea = p.Sea[i] && p.Sea[i + 1];
            if (sea) g.FillRect(X(p.D[i]), py1 - 3, X(p.D[i + 1]) - X(p.D[i]) + 0.6, 3, ColSea);
            else g.FillPolygon(new[] { new P2(X(p.D[i]), Y(p.H[i])), new P2(X(p.D[i + 1]) + 0.4, Y(p.H[i + 1])), new P2(X(p.D[i + 1]) + 0.4, py1), new P2(X(p.D[i]), py1) }, ColLand);
        }
        Line(g, x0, py1, x1, py1, th.Muted);
        for (double d = 0; d <= len; d += stepD) { string t = (d / 1000).ToString("0", Ci) + (d + stepD > len ? " km" : ""); g.DrawText(t, X(d) - (d + stepD > len ? 24 : 3), py1 + 2, 10, th.Muted); }
        Line(g, X(0), Y(p.BaseHeight), X(0), Y(p.BaseHeight + v.HeightM), 0xFFC0392B, 2.5);
        g.FillEllipse(X(0), Y(p.BaseHeight + v.HeightM), 3.5, 3.5, 0xFFC0392B);
        g.DrawText("m", 14, y, 10, th.Muted);

        // --- lobo: dBi contro elevazione, 0-60 gradi
        y = py1 + 26;
        g.DrawText(PropTable.BandNames[v.Band] + "  ·  " + v.AntName, 14, y, 12, th.Text, true);
        y += 20;
        double gy1 = h - 58, gh = Math.Max(80, gy1 - y), elMax = 60;
        double gTop = Math.Ceiling((Math.Max(v.Real.Take(241).Max(), v.Flat.Take(241).Max()) + 1) / 5) * 5, gBot = gTop - 35;
        double Gx(double el) => x0 + (x1 - x0) * el / elMax;
        double Gy(double db) => gy1 - gh * (Math.Max(gBot, Math.Min(gTop, db)) - gBot) / (gTop - gBot);
        if (v.Angles != null)
            for (int e = 0; e <= 60; e++) if (v.Angles[e] > 0) g.FillRect(Gx(Math.Max(0, e - 0.45)), gy1 - gh * v.Angles[e], Gx(0.9) - Gx(0), gh * v.Angles[e], Theme.WithAlpha(ColAng, 150));
        for (double db = gBot; db <= gTop; db += 5) { Line(g, x0, Gy(db), x1, Gy(db), th.Line); Right(g, db.ToString("0", Ci), x0 - 6, Gy(db) - 7, th.Muted); }
        for (int e = 0; e <= elMax; e += 5) { Line(g, Gx(e), gy1, Gx(e), gy1 + 3, th.Muted); var t = e + "°"; g.DrawText(t, Gx(e) - g.MeasureText(t, 10).X / 2, gy1 + 4, 10, th.Muted); }
        Curve(g, v.Flat, Gx, Gy, ColFlat, 1.5); Curve(g, v.Real, Gx, Gy, ColReal, 2.4);
        g.DrawText("dBi", 14, y - 2, 10, th.Muted);

        // legenda sotto
        double lx = 14, ly = h - 36;
        void Leg(uint c, string t) { g.FillRect(lx, ly + 4, 16, 5, c); g.DrawText(t, lx + 21, ly, 11, th.Text); lx += 21 + g.MeasureText(t, 11).X + 18; }
        Leg(ColReal, L.T("sul terreno vero")); Leg(ColFlat, L.T("sul suolo piatto"));
        if (v.Angles != null) Leg(ColAng, L.F("angoli d'arrivo verso {0} nelle 24 ore (VOACAP)", v.Dest));
        ly += 17; lx = 14;
        if (v.Angles != null)
        {
            // guadagno medio agli angoli che servono: la differenza dice se il posto aiuta
            double sw = 0, sr = 0, sf = 0;
            for (int e = 0; e <= 90; e++) if (v.Angles[e] > 0) { sw += v.Angles[e]; sr += v.Angles[e] * Math.Pow(10, v.Real[e * 4] / 10); sf += v.Angles[e] * Math.Pow(10, v.Flat[e * 4] / 10); }
            double r = 10 * Math.Log10(sr / sw), f = 10 * Math.Log10(sf / sw);
            g.DrawText(L.F("Agli angoli che servono: {0:0.0} dBi sul terreno, {1:0.0} dBi sul piatto: {2} dB", r, f, (r - f >= 0 ? "+" : "") + (r - f).ToString("0.0", Ci)), lx, ly, 11, r >= f ? 0xFF1B7F3A : 0xFFC0392B, true);
        }
        else g.DrawText(L.T("Scegli una destinazione e punta l'azimut verso di lei per vedere gli angoli d'arrivo."), lx, ly, 11, th.Muted);
    }

    static double Nice(double v) { double e = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, v)))); double m = v / e; return (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * e; }
    static void Line(ICanvas g, double xa, double ya, double xb, double yb, uint c, double t = 1) => g.DrawPolyline(new[] { new P2(xa, ya), new P2(xb, yb) }, c, t);
    static void Right(ICanvas g, string t, double x, double y, uint c) => g.DrawText(t, x - g.MeasureText(t, 10).X, y, 10, c);
    static void Curve(ICanvas g, double[] a, Func<double, double> gx, Func<double, double> gy, uint c, double t) =>
        g.DrawPolyline(Enumerable.Range(0, 241).Select(q => new P2(gx(q * 0.25), gy(a[q]))).ToArray(), c, t);
}
