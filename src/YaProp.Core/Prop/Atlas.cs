// Linguetta "Mappe per banda": una mappa piccola per ogni banda, tutte alla stessa ora. Due letture: la qualità della propagazione
// (stazione di riferimento, 100 W con antenna isotropa) e dove si arriva con la propria antenna, altezza, potenza e modo.
using System.Globalization;

namespace YaProp.Core.Prop;

public sealed class AtlasRenderer : IPageRenderer
{
    public List<HitArea> Hits { get; } = new List<HitArea>();
    public void Wheel(int steps) { }
    /// <summary>Clic su una mappa: si passa alla mappa grande di quella banda.</summary>
    public Action<string> OpenBand;

    const double LatTop = 84, LatBot = -60;   // fuori resta l'Antartide
    static List<LatLon[]> _land;
    readonly Dictionary<int, uint[]> _raster = new Dictionary<int, uint[]>();
    int _version = -1;

    /// <summary>Coste alleggerite: per undici mappe piccole basta un punto ogni grado.</summary>
    static List<LatLon[]> Land()
    {
        if (_land != null) return _land;
        BaseMap.Load();
        var res = new List<LatLon[]>();
        foreach (var ring in BaseMap.Land)
        {
            var l = new List<LatLon> { ring[0] };
            foreach (var p in ring) { var q = l[l.Count - 1]; if (Math.Abs(p.Lat - q.Lat) + Math.Abs(p.Lon - q.Lon) >= 1) l.Add(p); }
            if (l.Count >= 4 && l.Min(p => p.Lat) > LatBot) res.Add(l.ToArray());
        }
        return _land = res;
    }

    public void Draw(ICanvas g, AppState st, Theme th, double w, double h)
    {
        Hits.Clear();
        g.FillRect(0, 0, w, h, th.Page);
        double x = 12, y = 8;
        // le due letture, da cliccare
        foreach (var (kind, name) in new[] { (CoverageKind.Quality, L.T("Qualità della propagazione")), (CoverageKind.Reach, L.T("Dove arrivo io")) })
        {
            bool on = st.AtlasKind == kind;
            double bw = g.MeasureText(name, 12, true).X + 20;
            g.FillRoundRect(x, y, bw, 22, 4, on ? th.Accent : th.Panel); g.StrokeRoundRect(x, y, bw, 22, 4, on ? th.Accent : th.Line, 1);
            g.DrawText(name, x + 10, y + 3, 12, on ? th.AccentFg : th.Text, true);
            string k = kind;
            Hits.Add(new HitArea { X = x, Y = y, W = bw, H = 22, Text = "", Click = () => st.SetAtlasKind(k) });
            x += bw + 6;
        }
        var maps = st.Atlas;
        var c0 = maps?[0];
        g.DrawText(L.F("ore {0:00} UTC", st.CoverageHourNow) + (st.CoverageBusy ? "  ·  " + L.T("aggiornamento…") : ""), x + 8, y + 3, 12, th.Text, true);
        y += 28;
        string sub = st.AtlasKind == CoverageKind.Reach ? L.F("{0}, {1:0.#} W, {2}: la mia stazione, si cambia nel riquadro a sinistra", st.StationAnt, st.Prop.PowerW, PropSettings.Modes[st.Prop.Mode])
            : L.T("Che cosa passa con 100 W e un'antenna isotropa, nella giornata mediana del mese: non dipende dalla mia antenna");
        g.DrawText(sub, 12, y, 11, th.Muted);
        y += 20;
        if (maps == null) { g.DrawText(L.T("calcolo in corso…"), 12, y + 10, 12, th.Muted); return; }
        if (_version != st.AtlasVersion) { _raster.Clear(); _version = st.AtlasVersion; }

        int n = maps.Length + 1;
        // colonne: quelle che fanno le mappe più grandi (rapporto 360:144 più il titolo)
        int cols = 1; double best = 0;
        for (int c = 1; c <= 6; c++)
        {
            int r = (n + c - 1) / c;
            double tw = Math.Min((w - 24 - (c - 1) * 10) / c, ((h - y - 8 - (r - 1) * 8) / r - 19) * 360 / (LatTop - LatBot));
            if (tw > best) { best = tw; cols = c; }
        }
        double mw = Math.Max(120, best), mh = mw * (LatTop - LatBot) / 360;
        for (int i = 0; i < maps.Length; i++) Tile(g, st, th, maps[i], i, 12 + i % cols * (mw + 10), y + i / cols * (mh + 27), mw, mh);
        Legend(g, th, maps, 12 + (n - 1) % cols * (mw + 10), y + (n - 1) / cols * (mh + 27), mw);
    }

    void Tile(ICanvas g, AppState st, Theme th, PropCoverage c, int i, double x, double y, double mw, double mh)
    {
        string band = i < PropTable.BandNames.Length ? PropTable.BandNames[i] : "6m";
        var zones = Zones(c);
        g.DrawText(band, x + 2, y, 13, th.Text, true);
        double bx = x + 2 + g.MeasureText(band, 13, true).X + 8;
        string head = c.Kind == CoverageKind.EsProb ? L.T("strato Es, probabilità")
            : zones.Count == 0 ? L.T("chiusa") : string.Join(" ", zones.Select(z => L.T(WorldZones.Short[z.z])));
        while (head.Length > 3 && g.MeasureText(head, 10).X > mw - (bx - x)) head = head.Substring(0, head.Length - 2) + "…";
        g.DrawText(head, bx, y + 3, 10, th.Muted);
        y += 18;
        g.FillRect(x, y, mw, mh, th.MapSea);
        double X(double lon) => x + (lon + 180) / 360 * mw;
        double Y(double lat) => y + (LatTop - Math.Max(LatBot, Math.Min(LatTop, lat))) / (LatTop - LatBot) * mh;
        foreach (var r in Land()) g.FillPolygon(r.Select(p => new P2(X(p.Lon), Y(p.Lat))).ToArray(), th.MapLand);
        const int rw = 180, rh = 72;
        if (!_raster.TryGetValue(i, out var px))
        {
            px = new uint[rw * rh];
            for (int b = 0; b < rh; b++)
                for (int a = 0; a < rw; a++)
                {
                    var (v, rel) = c.At(LatTop - (b + 0.5) * (LatTop - LatBot) / rh, -180 + (a + 0.5) * 2);
                    uint col = MapRenderer.CoverageColor(c, v, rel, out _);
                    if (col != 0) px[b * rw + a] = (col & 0xFFFFFF) | 0xA8000000;
                }
            _raster[i] = px;
        }
        g.DrawImage(px, rw, rh, x, y, mw, mh);
        foreach (var r in Land()) g.DrawPolyline(r.Select(p => new P2(X(p.Lon), Y(p.Lat))).ToArray(), th.MapCoast, 0.5);
        g.FillEllipse(X(st.Home.Lon), Y(st.Home.Lat), 2.6, 2.6, th.Home);
        g.StrokeRoundRect(x, y, mw, mh, 0, th.Line, 1);
        string tip = band + "\n" + (c.Kind == CoverageKind.EsProb ? L.T("I 50 MHz non sono calcolati da VOACAP: si vede la probabilità che li apra lo strato Es.")
            : zones.Count == 0 ? L.T("chiusa") : string.Join("\n", zones.Select(z => L.T(WorldZones.Names[z.z]) + ": " + z.txt)));
        Hits.Add(new HitArea { X = x, Y = y - 18, W = mw, H = mh + 18, Text = tip + "\n" + L.T("Clic: mappa grande di questa banda"), Click = () => OpenBand?.Invoke(band) });
    }

    /// <summary>Zone del mondo in cui la banda è aperta, dalla migliore, con il giudizio nel punto migliore della zona.</summary>
    static List<(int z, double v, string txt)> Zones(PropCoverage c)
    {
        var l = new List<(int z, double v, string txt)>();
        if (c.Kind == CoverageKind.EsProb) return l;
        var edges = c.Kind == CoverageKind.Reach ? CoverageKind.ReachEdges : CoverageKind.QualityEdges;
        var names = c.Kind == CoverageKind.Reach ? CoverageKind.ReachNames : CoverageKind.QualityNames;
        for (int z = 0; z < WorldZones.Names.Length; z++)
        {
            double v = WorldZones.Points[z].Select(p => c.At(p.Lat, p.Lon).Val).Select(q => double.IsNaN(q) ? -999 : q).Max();
            int k = -1; for (int i = 0; i < edges.Length; i++) if (v >= edges[i]) k = i;
            // per "dove arrivo" il primo gradino (difficile) non basta a dire che si arriva
            if (k >= (c.Kind == CoverageKind.Reach ? 1 : 0)) l.Add((z, v, L.T(names[k])));
        }
        return l.OrderByDescending(t => t.v).ToList();
    }

    static void Legend(ICanvas g, Theme th, PropCoverage[] maps, double x, double y, double mw)
    {
        g.DrawText(L.T("Legenda"), x + 2, y, 13, th.Text, true);
        y += 20;
        foreach (var (col, txt) in Enumerable.Reverse(MapRenderer.CoverageScale(maps[0])))
        {
            g.FillRoundRect(x + 2, y + 1, 12, 12, 2, col); g.DrawText(txt, x + 19, y, 11, th.Text); y += 17;
        }
        g.DrawText(L.T("6m: probabilità dello strato Es"), x + 2, y + 2, 11, th.Muted); y += 18;
        double cx = x + 2;
        foreach (var (col, txt) in MapRenderer.CoverageScale(maps[maps.Length - 1]))
        {
            double tw = 15 + g.MeasureText(txt, 10).X + 8;
            if (cx + tw > x + mw) { cx = x + 2; y += 15; }
            g.FillRoundRect(cx, y + 1, 11, 11, 2, col); g.DrawText(txt, cx + 14, y, 10, th.Text); cx += tw;
        }
    }
}
