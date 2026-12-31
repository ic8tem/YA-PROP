using YaProp.Core.Prop;
using System.Globalization;

namespace YaProp.Core;

/// <summary>Area sensibile al mouse (fumetto, punto, quadrato) con il testo del suggerimento.</summary>
public sealed class HitArea
{
    public double X, Y, W, H;
    public string Text = "";
    /// <summary>Stazione della nuvoletta (per il doppio clic che chiede al programma digitale di chiamarla).</summary>
    public string Call = "", Grid = "";
    /// <summary>Stazione che con un clic diventa la destinazione della previsione (nome e posizione).</summary>
    public string Dest = "";
    public LatLon? Pos;
    public bool Approx;
    /// <summary>Frequenza (Hz) su cui un clic porta la radio, se l'opzione è accesa; 0 = nessuna.</summary>
    public double Hz;
    /// <summary>Nelle linguette disegnate (IPageRenderer): che cosa fa il clic; null = niente.</summary>
    public Action Click;
    public bool Contains(double x, double y) => x >= X && x <= X + W && y >= Y && y <= Y + H;
}

/// <summary>
/// Disegno della mappa a livelli, uguale per le due versioni (Avalonia e Windows 7). Ogni livello si accende e si spegne
/// dalle caselle: base (terre, coste, confini), griglia Maidenhead, copertura VOACAP, greyline, KC2G, aurora NOAA, quadrati LoTW,
/// QSO dei log, destinazione con le traiettorie SP e LP, le mie decodifiche UDP. Gli spot di PSKReporter, RBN e cluster non si
/// disegnano: è la differenza con YA-GT.
/// </summary>
public sealed class MapRenderer
{
    public readonly Projection Proj = new Projection();
    public readonly List<HitArea> Hits = new List<HitArea>();
    /// <summary>Nell'ultimo disegno c'era almeno una nuvoletta lampeggiante (quadrato nuovo): la finestra ridisegna ogni mezzo secondo.</summary>
    public bool Blinking;
    public const uint ColNewSquare = 0xFFFF2D95;

    /// <summary>Quadrato della stazione: quello dichiarato o, se la posizione non è solo quella del paese, quello della posizione.</summary>
    static string Grid4(string grid, LatLon pos, bool approx)
    {
        if (grid != null && grid.Length >= 4 && Locator.IsValid(grid.Substring(0, 4))) return grid.Substring(0, 4).ToUpperInvariant();
        return approx ? "" : Locator.FromLatLon(pos.Lat, pos.Lon).Substring(0, 4);
    }

    /// <summary>La stazione è in un quadrato non ancora lavorato (secondo i quadrati colorati della banda scelta)? Lampeggia
    /// finché resta nuovo e comunque almeno 2 minuti da quando è comparso.</summary>
    bool NewSquare(AppState st, Frame f, string call, string g4, out bool blink)
    {
        blink = false;
        if (!st.LayerLotw || f.Squares == null || f.Squares.Count == 0 || g4 == "") return false;
        bool isNew = !f.Squares.ContainsKey(g4);
        var key = call + "|" + g4;
        var now = DateTime.UtcNow;
        lock (st.NewSquareSeen)
        {
            if (isNew && !st.NewSquareSeen.ContainsKey(key)) st.NewSquareSeen[key] = now;
            blink = isNew || st.NewSquareSeen.TryGetValue(key, out var t0) && now - t0 < TimeSpan.FromMinutes(2);
        }
        if (blink) Blinking = true;
        return isNew;
    }

    static bool BlinkOn => DateTime.UtcNow.Millisecond < 500;
    public const uint ColHeard = 0xFF1F6FD1;   // bordo dei punti di chi mi ha sentito, come in YA-GT
    public static readonly uint ColDecode = 0xFF0F766E;    // bordo delle nuvolette delle mie decodifiche (verde petrolio)

    // --- cache delle geometrie in coordinate mondo (cambiano solo con proiezione e stazione)
    ProjKind _cacheKind = (ProjKind)(-1);
    LatLon _cacheHome;
    readonly List<(P2[] ring, double x0, double y0, double x1, double y1)> _land = new List<(P2[], double, double, double, double)>();
    readonly List<(P2[] line, double x0, double y0, double x1, double y1)> _coast = new List<(P2[], double, double, double, double)>();
    readonly List<(P2[] line, double x0, double y0, double x1, double y1)> _borders = new List<(P2[], double, double, double, double)>();

    // --- cache del raster (notte + aurora)
    uint[] _raster; int _rw, _rh; string _rasterKey = "";

    static (double, double, double, double) Box(IList<P2> pts)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var p in pts) { if (p.X < x0) x0 = p.X; if (p.Y < y0) y0 = p.Y; if (p.X > x1) x1 = p.X; if (p.Y > y1) y1 = p.Y; }
        return (x0, y0, x1, y1);
    }

    void EnsureGeometry()
    {
        if (_cacheKind == Proj.Kind && _cacheHome.Lat == Proj.Home.Lat && _cacheHome.Lon == Proj.Home.Lon) return;
        _cacheKind = Proj.Kind; _cacheHome = Proj.Home;
        _land.Clear(); _coast.Clear(); _borders.Clear();
        foreach (var ring in BaseMap.Land)
        {
            var r = Proj.ProjectRing(ring);
            if (r != null) { var b = Box(r); _land.Add((r, b.Item1, b.Item2, b.Item3, b.Item4)); }
            foreach (var seg in Proj.ProjectLine(ring, true)) { var a = seg.ToArray(); var b = Box(a); _coast.Add((a, b.Item1, b.Item2, b.Item3, b.Item4)); }
        }
        foreach (var line in BaseMap.Borders)
            foreach (var seg in Proj.ProjectLine(line)) { var a = seg.ToArray(); var b = Box(a); _borders.Add((a, b.Item1, b.Item2, b.Item3, b.Item4)); }
    }

    bool Visible(double x0, double y0, double x1, double y1, double off)
    {
        var a = Proj.ToScreen(x0 + off, y0); var b = Proj.ToScreen(x1 + off, y1);
        return !(b.X < 0 || a.X > Proj.Width || b.Y < 0 || a.Y > Proj.Height);
    }

    /// <summary>
    /// Clic sulla mappa senza trascinare: la stazione disegnata sotto il mouse (mia decodifica, QSO del log) o il punto cliccato
    /// diventa la destinazione della previsione; un clic sulla propria stazione, o di nuovo sulla destinazione, la toglie.
    /// Restituisce vero se la destinazione è cambiata. In YA-GT si cliccavano i fumetti degli spot, che qui non ci sono
    /// (Claude, 22/12/2026).
    /// </summary>
    public bool Click(AppState st, double x, double y)
    {
        for (int i = Hits.Count - 1; i >= 0; i--)
        {
            var h = Hits[i];
            if (h.Dest == "" || !h.Pos.HasValue || !h.Contains(x, y)) continue;
            st.TuneTo(h.Dest, h.Hz);
            if (!st.ClickPaths) return false;
            st.SetDest(h.Dest, h.Pos, h.Approx);
            return true;
        }
        if (!st.ClickPaths) return false;
        bool Near(LatLon p)
        {
            Proj.Forward(p.Lat, p.Lon, out var px, out var py);
            foreach (var off in Proj.WorldCopies()) { var s = Proj.ToScreen(px + off, py); if (Math.Abs(s.X - x) <= 9 && Math.Abs(s.Y - y) <= 9) return true; }
            return false;
        }
        if (Near(st.Home) || st.DestPos.HasValue && Near(st.DestPos.Value))
        {
            if (!st.DestPos.HasValue) return false;
            st.SetDest("", null);
            return true;
        }
        if (!PointAt(x, y, out var ll)) return false;
        st.SetDest(Locator.FromLatLon(ll.Lat, ll.Lon), ll);
        return true;
    }

    /// <summary>Punto geografico sotto il mouse (falso fuori dalla mappa).</summary>
    public bool PointAt(double x, double y, out LatLon p)
    {
        Proj.ToWorld(x, y, out var wx, out var wy);
        if (Proj.OneWorld) { var (l, r) = Proj.WorldEdges(); if (x < l || x > r) { p = default(LatLon); return false; } }
        if (Proj.Kind == ProjKind.Mercator) wx = ((wx + 1) % 2 + 2) % 2 - 1;
        bool ok = Proj.Inverse(wx, wy, out var lat, out var lon);
        p = new LatLon(lat, lon);
        return ok;
    }

    /// <summary>
    /// Riga del mouse: locatore, coordinate, distanza e azimut del punto; con la copertura accesa anche l'SNR previsto e
    /// l'affidabilità in quel punto (aggiunta di Claude, 22/12/2026).
    /// </summary>
    public string PointText(AppState st, double x, double y)
    {
        if (!PointAt(x, y, out var p)) return "";
        var t = $"{Locator.FromLatLon(p.Lat, p.Lon)}  {p.Lat:0.00}°, {p.Lon:0.00}°  ·  {Geo.DistKm(st.Home, p):N0} km, az {Geo.Azimuth(st.Home, p):0}°";
        var cov = st.LayerCoverage ? st.Coverage : null;
        if (cov != null)
        {
            var v = CoverageText(cov, p.Lat, p.Lon);
            if (v != "") t += "  ·  " + v;
            var sf = st.Field?.Text(st.CoverageBand, p) ?? "";
            if (sf != "" && !st.MapOtherHour) t += "  ·  " + sf;
        }
        if (st.LayerIota && st.Iota.Groups.Count > 0)
        {
            var io = st.Iota.At(p);
            if (io.Count > 0) t += "  ·  IOTA? " + string.Join(", ", io.Select(i => i.Ref + " " + i.Name));
        }
        return t;
    }

    /// <summary>Valore della mappa della previsione nel punto, per la riga del mouse.</summary>
    static string CoverageText(PropCoverage cov, double lat, double lon)
    {
        var ci = CultureInfo.InvariantCulture;
        var (v, rel) = cov.At(lat, lon);
        if (double.IsNaN(v)) return "";
        string Pc(double x) => (x * 100).ToString(x < 0.1 ? "0.#" : "0", ci) + "%";
        double muf = cov.MufAt(lat, lon);
        string mufText = double.IsNaN(muf) ? "" : ", MUF " + muf.ToString("0.0", ci) + " MHz";
        switch (cov.Kind)
        {
            case CoverageKind.Snr: return $"VOACAP {cov.Band}: " + (rel < 0.01 ? "—" : (v >= 0 ? "+" : "") + v.ToString("0", ci) + " dB, " + Pc(rel)) + mufText;
            case CoverageKind.Quality:
            {
                int q = -1; for (int i = 0; i < CoverageKind.QualityEdges.Length; i++) if (v >= CoverageKind.QualityEdges[i]) q = i;
                return cov.Band + ": " + L.T(q < 0 ? "chiusa" : CoverageKind.QualityNames[q]) + mufText;
            }
            case CoverageKind.Reach:
            {
                int q = -1; for (int i = 0; i < CoverageKind.ReachEdges.Length; i++) if (v >= CoverageKind.ReachEdges[i]) q = i;
                return cov.Band + ": " + (q < 0 ? L.T("non ci si arriva") : L.T(CoverageKind.ReachNames[q]) + ", " + Pc(v)) + mufText;
            }
            case CoverageKind.Rel: return $"VOACAP {cov.Band}: {Pc(v)}{mufText}";
            case CoverageKind.Best: return L.T("Banda migliore") + ": " + (v >= 0 ? PropTable.BandNames[(int)v] + ", " + Pc(rel) : "—") + mufText;
            case CoverageKind.Muf: return "MUF F " + v.ToString("0.0", ci) + " MHz";
            case CoverageKind.FoEs: return "foEs " + v.ToString("0.0", ci) + " MHz";
            case CoverageKind.EsMuf: return "MUF Es " + v.ToString("0.0", ci) + " MHz";
            default: return $"Es 50 MHz: {Pc(v)}{mufText}";
        }
    }

    /// <summary>Colori per banda, dal viola dei 160 m al rosso scuro dei 6 m: valgono per la banda migliore e per la MUF (banda più alta sotto la MUF).</summary>
    public static readonly uint[] BandColors = { 0xFF5B3A8C, 0xFF3F5FBF, 0xFF2F8FD0, 0xFF1FA7A0, 0xFF3FA34D, 0xFF9BBF2A, 0xFFE6C229, 0xFFF08A24, 0xFFD9432F, 0xFFB01E6B, 0xFF6B0F1A };
    static readonly double[] BandEdges = { 1.8, 3.5, 5.3, 7.0, 10.1, 14.0, 18.07, 21.0, 24.89, 28.0, 50.0 };
    static readonly double[] FoEsEdges = { 0, 2, 3, 4, 5, 7, 9 };
    static readonly uint[] FoEsColors = { 0xFFD5DCE6, 0xFF9EC5E8, 0xFF4FA3D1, 0xFF3FA34D, 0xFFE6C229, 0xFFF08A24, 0xFFD62839 };
    static readonly double[] ProbEdges = { 0.01, 0.03, 0.1, 0.25, 0.5 };
    static readonly uint[] ProbColors = { 0xFF9EC5E8, 0xFF3FA34D, 0xFFE6C229, 0xFFF08A24, 0xFFD62839 };
    static readonly double[] RelEdges = { 0.1, 0.3, 0.5, 0.7, 0.9 };
    static readonly uint[] RelColors = { 0xFFFFE9A0, 0xFFE3E08A, 0xFFB5D77A, 0xFF6FBF63, 0xFF2E8B4F };

    static readonly uint[] QualityColors = { 0xFF7FB2E5, 0xFFF2D24B, 0xFF7CC36A, 0xFF1B8A3E };
    static readonly uint[] ReachColors = { 0xFFF0A04B, 0xFFF2D24B, 0xFF2E9E4F };

    static uint Step(double v, double[] edges, uint[] cols) { uint c = 0; for (int i = 0; i < edges.Length && v >= edges[i]; i++) c = cols[i]; return c; }

    /// <summary>Colore della mappa della previsione (0 = niente) e quanto è pieno, da 0 a 1.</summary>
    public static uint CoverageColor(PropCoverage c, double v, double rel, out double full)
    {
        full = 1;
        if (double.IsNaN(v)) return 0;
        switch (c.Kind)
        {
            case CoverageKind.Snr:
                if (double.IsNaN(rel) || rel < 0.1 || v < c.ReqSnr - 3) return 0;
                full = 0.25 + 0.75 * rel; return SnrColor(v);
            case CoverageKind.Best:
                if (v < 0) return 0;
                full = Math.Min(1, 0.35 + 0.65 * rel); return BandColors[(int)v];
            case CoverageKind.Quality: return Step(v, CoverageKind.QualityEdges, QualityColors);
            case CoverageKind.Reach: return Step(v, CoverageKind.ReachEdges, ReachColors);
            case CoverageKind.Rel: return Step(v, RelEdges, RelColors);
            case CoverageKind.FoEs: return Step(v, FoEsEdges, FoEsColors);
            case CoverageKind.EsProb: return Step(v, ProbEdges, ProbColors);
            default: return Step(v, BandEdges, BandColors);   // MUF F e MUF Es
        }
    }

    public static List<(uint col, string txt)> CoverageScale(PropCoverage c)
    {
        var ci = CultureInfo.InvariantCulture;
        List<(uint, string)> Mk(double[] e, uint[] col, Func<double, string> f) => e.Select((x, i) => (col[i], f(x))).ToList();
        switch (c.Kind)
        {
            case CoverageKind.Quality: return QualityColors.Select((k, i) => (k, L.T(CoverageKind.QualityNames[i]))).ToList();
            case CoverageKind.Reach: return ReachColors.Select((k, i) => (k, L.T(CoverageKind.ReachNames[i]))).ToList();
            case CoverageKind.Best: return PropTable.BandNames.Select((n, i) => (BandColors[i], n)).ToList();
            case CoverageKind.Rel: return Mk(RelEdges, RelColors, x => "≥ " + (x * 100).ToString("0", ci) + "%");
            case CoverageKind.FoEs: return Mk(FoEsEdges, FoEsColors, x => x == 0 ? "< 2" : "≥ " + x.ToString("0", ci));
            case CoverageKind.EsProb: return Mk(ProbEdges, ProbColors, x => "≥ " + (x * 100).ToString("0", ci) + "%");
            case CoverageKind.Muf: case CoverageKind.EsMuf: return Mk(BandEdges, BandColors, x => "≥ " + x.ToString("0.#", ci));
            default: return new List<(uint, string)>();
        }
    }

    static double Lum(uint c) => ((c >> 16) & 255) * 0.299 + ((c >> 8) & 255) * 0.587 + (c & 255) * 0.114;

    // ================================================================== disegno

    public void Render(ICanvas g, AppState st, Theme th, double width, double height)
    {
        Hits.Clear();
        Blinking = false;
        Proj.Width = width; Proj.Height = height;
        if (Proj.Kind != st.Proj || Proj.Single != st.SingleWorld || Proj.Home.Lat != st.Home.Lat || Proj.Home.Lon != st.Home.Lon)
        {
            Proj.Kind = st.Proj; Proj.Single = st.SingleWorld;
            Proj.SetHome(st.Home);
            Proj.Fit();
        }
        EnsureGeometry();
        var f = st.Current;
        var utc = st.MapUtc(f.Utc);   // con un'altra ora scelta la greyline è quella di quell'ora, e i livelli in diretta non si disegnano
        bool live = !st.MapOtherHour;
        bool merc = Proj.Kind == ProjKind.Mercator;
        var offs = Proj.WorldCopies().ToList();

        // --- 1. fondo e terre
        g.FillRect(0, 0, width, height, merc ? th.MapSea : th.Page);
        P2 c0 = Proj.ToScreen(0, 0);
        double rad = Proj.Scale;
        if (!merc)
        {
            g.FillEllipse(c0.X, c0.Y, rad, rad, th.MapSea);
            g.PushClipEllipse(c0.X, c0.Y, rad, rad);
        }
        // un mondo solo: fuori dai suoi bordi non si disegna niente
        var edge = Proj.OneWorld ? Proj.WorldEdges() : (Left: double.MinValue, Right: double.MaxValue);
        if (Proj.OneWorld)
        {
            if (edge.Left > 0 || edge.Right < width) { g.FillRect(0, 0, width, height, th.Page); g.FillRect(edge.Left, 0, edge.Right - edge.Left, height, th.MapSea); }
            g.PushClipRect(edge.Left, 0, edge.Right - edge.Left, height);
        }
        foreach (var off in offs)
            foreach (var l in _land)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.FillPolygon(Proj.ToScreen(l.ring, off), th.MapLand);
        // --- 2. raster: notte (greyline) e aurora
        if (st.LayerGreyline || st.LayerAurora && st.Aurora.Valid || st.LayerCoverage && st.Coverage != null) DrawRaster(g, st, th, utc);

        uint border = st.LayerCoverage && !th.Dark ? 0xFF6B7280 : th.MapBorder;   // più scuri sopra i colori
        // --- 2b. confini e coste, sempre, sopra i colori della previsione
        foreach (var off in offs)
        {
            foreach (var l in _borders)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), border, 1);
            foreach (var l in _coast)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), th.MapCoast, 0.9);
        }

        // --- 3. KC2G
        if (st.LayerKc2g && live) DrawKc2g(g, st, th, offs);

        // --- 4. griglia Maidenhead
        if (st.LayerGrid) DrawGrid(g, th, offs);

        // --- 5. quadrati LoTW
        if (st.LayerLotw) DrawSquares(g, st, f, offs);

        // --- 5b. ionosonde GIRO
        if (st.LayerGiro && live) DrawGiro(g, st, offs);

        // --- 6. terminatore
        if (st.LayerGreyline) DrawTerminator(g, th, utc, offs);

        // --- 7. percorsi delle decodifiche e traiettoria SP/LP della destinazione
        if (st.LayerPaths && st.LayerDecodes) foreach (var d in f.Decodes) DrawPath(g, st.Home, d.Pos, Theme.WithAlpha(ColDecode, 160), offs);
        _destBox.Clear();
        if (st.ClickPaths && st.DestPos.HasValue) DrawSpLp(g, st, st.Home, st.DestPos.Value, st.DestName, offs);

        // --- 8. QLog
        if (st.LayerQLog) DrawQLog(g, f, offs);

        if (!merc)
        {
            g.PopClip();
            g.StrokeEllipse(c0.X, c0.Y, rad, rad, th.MapCoast, 1.2);
            DrawAzimuthRing(g, th, c0, rad);
        }

        // --- 9. nuvolette delle mie decodifiche: le più forti hanno la precedenza sul posto
        var placed = new List<(double x, double y, double w, double h)>();
        var home = Proj.Screen(st.Home);
        placed.Add((home.X - 8, home.Y - 8, 16, 16));
        placed.AddRange(_destBox);   // le etichette non coprono il riquadro della destinazione
        if (st.LayerDecodes) DrawDecodes(g, st, f, offs, placed);
        if (st.LayerHeard && live) DrawHeard(g, st, f, offs);

        // --- 9b. MUF per zona del mondo
        if (st.LayerCoverage && st.Coverage?.Kind == CoverageKind.Muf) DrawMufZones(g, st.Coverage, offs, placed);

        // --- 9c. etichette dei paesi, delle call area e dei gruppi IOTA, dove c'è posto
        if (st.LayerDxcc || st.LayerAreas || st.LayerIota) DrawGeoLabels(g, st, th, offs, placed);

        // --- 10. stazione
        foreach (var off in offs)
        {
            Proj.Forward(st.Home.Lat, st.Home.Lon, out var hx, out var hy);
            var h = Proj.ToScreen(hx + off, hy);
            if (h.X < -20 || h.X > width + 20) continue;
            g.FillEllipse(h.X, h.Y, 6.5, 6.5, 0xFFFFFFFF);
            g.FillEllipse(h.X, h.Y, 5, 5, th.Home);
            g.StrokeEllipse(h.X, h.Y, 6.5, 6.5, 0xFF000000, 1);
            var lbl = st.MyCall + " " + st.MyLoc;
            var sz = g.MeasureText(lbl, 11, true);
            g.FillRoundRect(h.X + 9, h.Y - sz.Y / 2 - 2, sz.X + 8, sz.Y + 4, 3, 0xE6FFFFFF);
            g.DrawText(lbl, h.X + 13, h.Y - sz.Y / 2, 11, 0xFF111827, true);
        }

        if (Proj.OneWorld)
        {
            g.PopClip();
            Hits.RemoveAll(q => q.X + q.W / 2 < edge.Left || q.X + q.W / 2 > edge.Right);
        }
        DrawLegend(g, st, th, width, height);
        if (st.LayerStats) DrawStats(g, st, f, width);
    }

    // ------------------------------------------------------------------ riquadro in alto a destra

    /// <summary>Indici del giorno, destinazione con la banda migliore di adesso, mie decodifiche e quadrati (se i livelli sono accesi).</summary>
    void DrawStats(ICanvas g, AppState st, Frame f, double width)
    {
        var s = f.Stats;
        var lines = new List<(string text, uint col, bool bold, double size)>();
        void Ln(string t, uint c = 0xFF111827, bool b = false, double sz = 10.5) => lines.Add((t, c, b, sz));
        string Snr(double v) => (Math.Round(v) >= 0 ? "+" : "") + (Math.Round(v) == 0 ? 0 : Math.Round(v)).ToString("0", CultureInfo.InvariantCulture) + " dB";
        // indici: SSN usato dalla previsione e Kp (rosso con la tempesta, da 5 in su)
        var wx = st.SpaceWx;
        bool waiting = st.Prop.SsnMode != "manual" && !wx.Ssn.HasValue && wx.Loaded == DateTime.MinValue;
        double ssn = st.CurrentSsn(st.Prop, out var ssnSrc);
        Ln((waiting ? "SSN …" : "SSN " + ssn.ToString("0", CultureInfo.InvariantCulture) + " (" + ssnSrc + ")") +
           (wx.Kp.HasValue ? "  ·  Kp " + wx.Kp.Value.ToString("0.0", CultureInfo.InvariantCulture) : ""), wx.Kp >= 5 ? 0xFFC0392B : 0xFF1E293B, true, 11.5);
        // destinazione
        if (!st.DestPos.HasValue) Ln(L.T("Clicca un punto della mappa per scegliere la destinazione"), 0xFF6D6D6D);
        else
        {
            double km = Geo.DistKm(st.Home, st.DestPos.Value), az = Geo.Azimuth(st.Home, st.DestPos.Value);
            if (st.Prop.LongPath) Ln(L.F("LP (via lunga) verso {0}: azimut {1:0}°, {2:N0} km", st.DestName, (az + 180) % 360, 2 * Math.PI * Geo.EarthKm - km), ColLP, true, 11);
            else Ln(L.F("SP (via breve) verso {0}: azimut {1:0}°, {2:N0} km", st.DestName, az, km), ColSP, true, 11);
            if (st.DestApprox) Ln("  " + L.T("posizione del paese (cty.dat)"), 0xFF6D6D6D);
            var t = st.PropResult;
            if (t == null) Ln("  " + L.T("Calcolo della previsione…"), 0xFF6D6D6D);
            else if (t.Error != "") Ln("  " + L.T("Errore nella previsione: ") + t.Error, 0xFFC0392B);
            else
            {
                int hour = DateTime.UtcNow.Hour, best = t.Best(hour);
                string Cell(int b)
                {
                    var c = t.Shown(hour, b);
                    return PropTable.BandNames[b] + (t.Alt == null || c == null || c.Rel < 0.1 ? "" : t.LongWins(hour, b) ? " LP" : " SP") + "  " + (c != null && c.Valid ? Snr(c.Snr) + "  " + (c.Rel * 100).ToString("0", CultureInfo.InvariantCulture) + "%" : "—");
                }
                string how = "  (" + PropSettings.Modes[t.Set.Mode] + ", " + t.Set.PowerW.ToString("0.#", CultureInfo.InvariantCulture) + " W)";
                Ln("  " + L.T("Migliore") + ": " + (best >= 0 ? Cell(best) + how : "—"), best >= 0 ? 0xFF1B7F3A : 0xFF6D6D6D, best >= 0);
                int sel = Array.IndexOf(PropTable.BandNames, st.BandFilter);
                if (sel >= 0 && sel != best) Ln("  " + Cell(sel));
                var sf = t.LongPath ? "" : st.Field?.Text(sel >= 0 ? sel : best, st.DestPos.Value) ?? "";
                if (sf != "") Ln("  " + sf, 0xFF1F6FD1);
                // si deve capire a colpo d'occhio se il terreno entra nel conto (IC8TEM, 23/12/2026)
                int hb = sel >= 0 ? sel : best;
                if (!t.Set.Terrain) Ln("  " + L.T("Terreno reale spento: si suppone l'orizzonte libero"), 0xFF6D6D6D);
                else if (hb >= 0 && t.LongWins(hour, hb)) { }   // l'orizzonte qui sotto è quello della via corta
                else if (hb >= 0 && t.HillLoss != null && t.TerrainHorizon != null)
                    Ln("  " + L.F("Orizzonte {0:0}°: toglie {1:0} dB in {2}", Math.Max(0, t.TerrainHorizon[hb]), t.HillLoss[hb], PropTable.BandNames[hb]), t.HillLoss[hb] >= 6 ? 0xFFC0392B : t.HillLoss[hb] >= 3 ? 0xFFD35400 : 0xFF6D6D6D);
                if (t.EsHops > 0)
                    Ln("  " + L.F("Es: foEs {0:0.0} MHz, MUF {1:0.0} MHz, probabilità 10 m {2:0}%, 6 m {3:0}%", t.EsFo[hour], t.EsMuf[hour], t.EsProb[hour, 0] * 100, t.EsProb[hour, 1] * 100),
                       t.EsProb[hour, 1] >= 0.25 ? 0xFFC0392B : 0xFF111827, t.EsProb[hour, 1] >= 0.25);
            }
        }
        if (st.ActivityOn && st.Activity.FirstAdd != default)
        {
            var act = st.Activity.Snapshot(DateTime.UtcNow);
            var top = Enumerable.Range(0, ActivityStore.BandList.Length).Select(b => (b, n: Enumerable.Range(0, WorldZones.Names.Length).Sum(z => act[b, z].Now), o: Enumerable.Range(0, WorldZones.Names.Length).Sum(z => act[b, z].Before)))
                                .Where(x => x.n > 0).OrderByDescending(x => x.n).Take(4).ToList();
            if (top.Count > 0)
                Ln(L.F("FT8 entro {0} km, 15 min: {1}", st.ActivityKm, string.Join(" · ", top.Select(x => ActivityStore.BandList[x.b] + " " + x.n + " " + new ActivityCell { Now = x.n, Before = x.o }.Trend))));
        }
        if (st.LayerDecodes && st.UdpEnabled)
        {
            var d = s.Decodes;
            Ln(L.T("Mie decodifiche (UDP)") + " · " + s.Band + " · " + (st.AgeMin < 60 ? st.AgeMin + " min" : st.AgeMin / 60 + " h"), ColDecode, true, 11);
            if (d.Stations == 0) Ln("  " + L.T("nessuna stazione"), 0xFF6D6D6D);
            else
            {
                Ln("  " + L.F("{0} stazioni · {1} quadrati · {2} paesi", d.Stations, d.Squares, d.Countries));
                Ln("  " + L.F("più lontana: {0} {1:N0} km", d.MaxCall, d.MaxKm));
                Ln("  " + L.F("migliore: {0} {1}", d.BestCall, d.BestSnr.HasValue ? Snr(d.BestSnr.Value) : "—"));
            }
        }
        if (st.LayerLotw)
        {
            Ln(L.F("Quadrati · {0}", f.SquaresTitle), 0xFF1E293B, true, 11);
            if (!s.HasSquares) Ln("  " + L.T("nessun QSO (scarica da LoTW, apri un ADIF o attiva QLog)"), 0xFF6D6D6D);
            else
            {
                Ln("  " + L.F("lavorati {0} · confermati {1} ({2:0}%)", s.SqWorked, s.SqConfirmed, s.SqWorked > 0 ? 100.0 * s.SqConfirmed / s.SqWorked : 0));
                Ln("  " + L.F("LoTW {0} · solo QSL {1} · non confermati {2}", s.SqLotw, s.SqConfirmed - s.SqLotw, s.SqWorked - s.SqConfirmed));
                if (f.SquaresGrey) Ln("  " + L.F("confermati su tutte le bande 80-10 m: {0}", s.SqAllHf));
            }
        }
        Ln(L.F("Aggiornato {0:HH:mm} UTC", f.Utc), 0xFF6D6D6D, false, 9.5);
        double w = 0, h = 8;
        foreach (var l in lines) { var m = g.MeasureText(l.text, l.size, l.bold); w = Math.Max(w, m.X); h += m.Y + 1; }
        w += 16;
        double x = width - w - 10, y = 10;
        g.FillRoundRect(x, y, w, h, 6, 0xEDFFFFFF);
        g.StrokeRoundRect(x, y, w, h, 6, 0xFFC3CBD5, 1);
        double cy = y + 4;
        foreach (var l in lines)
        {
            g.DrawText(l.text, x + 8, cy, l.size, l.col, l.bold);
            cy += g.MeasureText(l.text, l.size, l.bold).Y + 1;
        }
    }

    /// <summary>Pixel per grado di longitudine al centro della vista, per decidere quante etichette mostrare.</summary>
    double PxPerDeg => Proj.Scale / 180;

    void DrawBox(ICanvas g, IotaGroup b, List<double> offs, uint col)
    {
        // lati spezzati: con la proiezione azimutale non sono dritti
        const int N = 8; var pts = new List<P2>();
        LatLon C(double la, double x) { double lo = b.LonMin + x; return new LatLon(la, lo > 180 ? lo - 360 : lo); }
        var ring = Enumerable.Range(0, N).Select(i => C(b.LatMin, b.Width * i / N)).Concat(Enumerable.Range(0, N).Select(i => C(b.LatMin + (b.LatMax - b.LatMin) * i / N, b.Width)))
            .Concat(Enumerable.Range(0, N).Select(i => C(b.LatMax, b.Width * (N - i) / N))).Concat(Enumerable.Range(0, N + 1).Select(i => C(b.LatMax - (b.LatMax - b.LatMin) * i / N, 0))).ToArray();
        double prev = double.NaN;
        foreach (var p in ring)
        {
            Proj.Forward(p.Lat, p.Lon, out var x, out var y);
            if (!double.IsNaN(prev) && Math.Abs(x - prev) > 1) return;   // a cavallo del bordo della mappa: niente riquadro
            prev = x; pts.Add(new P2(x, y));
        }
        foreach (var off in offs)
        {
            var q = pts.Select(p => Proj.ToScreen(p.X + off, p.Y)).ToArray();
            if (q.Max(p => p.X) < 0 || q.Min(p => p.X) > Proj.Width || q.Max(p => p.Y) < 0 || q.Min(p => p.Y) > Proj.Height) continue;
            g.DrawPolyline(q, col, 1);
        }
    }

    void DrawGeoLabels(ICanvas g, AppState st, Theme th, List<double> offs, List<(double x, double y, double w, double h)> placed)
    {
        double ppd = PxPerDeg;
        // testo con un filo di fondo: si legge sopra i colori senza coprire la mappa
        bool Put(string t, LatLon p, double size, uint col, uint back, string tip, int tries = 1)
        {
            Proj.Forward(p.Lat, p.Lon, out var wx, out var wy);
            bool any = false;
            var sz = g.MeasureText(t, size, true);
            foreach (var off in offs)
            {
                var q = Proj.ToScreen(wx + off, wy);
                double w = sz.X + 4, h = sz.Y, x = q.X - w / 2, y = 0;
                bool ok = false;
                for (int k = 0; k < tries && !ok; k++)   // sul punto; se è occupato (l'isola è anche un paese o una call area) appena sotto o sopra
                {
                    y = q.Y - h / 2 + (k == 0 ? 0 : (k % 2 == 1 ? 1 : -1) * (k + 1) / 2 * (h + 3));
                    ok = !(x < 0 || y < 0 || x + w > Proj.Width || y + h > Proj.Height) && !placed.Any(r => x < r.x + r.w && x + w > r.x && y < r.y + r.h && y + h > r.y);
                }
                if (!ok) continue;
                placed.Add((x - 2, y - 1, w + 4, h + 2));
                g.FillRoundRect(x, y, w, h, 3, back); g.DrawText(t, x + 2, y, size, col, true);
                Hits.Add(new HitArea { X = x, Y = y, W = w, H = h, Text = tip });
                any = true;
            }
            return any;
        }
        uint veil = th.Dark ? 0x88101826 : 0x99FFFFFF;
        var areas = st.LayerAreas && ppd >= 3.5 ? CallAreas.All : new List<GeoLabel>();
        var withAreas = new HashSet<string>(areas.Select(a => a.Entity));
        if (st.LayerDxcc)
            foreach (var e in st.Cty.Entities.Where(e => !e.WaeOnly).OrderByDescending(e => e.Weight))
            {
                // i paesi con le call area visibili: basta un'etichetta fra le altre, col nome quando c'è spazio
                string t = ppd >= 9 ? e.Prefix + " " + e.Name : e.Prefix;
                if (!Put(t, new LatLon(e.Lat, e.Lon), 10, th.Dark ? 0xFFE5E7EB : 0xFF1F2937, veil, e.Name + " (" + e.Prefix + ")") && t != e.Prefix)
                    Put(e.Prefix, new LatLon(e.Lat, e.Lon), 10, th.Dark ? 0xFFE5E7EB : 0xFF1F2937, veil, e.Name + " (" + e.Prefix + ")");
            }
        foreach (var a in areas) Put(a.Text, a.Pos, 9, th.Dark ? 0xFF93C5FD : 0xFF1D4ED8, veil, a.Text + ": " + a.Name);
        // prima i gruppi che valgono per un intero paese DXCC: in risalto, e già da lontano
        if (st.LayerIota && ppd >= 3)
            foreach (var i in st.Iota.Groups.Where(x => st.Iota.Sure.Contains(x.Ref)))
            {
                string tip = "IOTA " + i.Ref + ": " + i.Name + "\n" + L.T("Tutto il paese DXCC vale questo riferimento.");
                if (ppd >= 18 && Put(i.Ref + " " + i.Name, i.Center, 9, 0xFFFFFFFF, 0xE6B45309, tip, 3)) continue;
                Put(i.Ref, i.Center, 9, 0xFFFFFFFF, 0xE6B45309, tip, 3);
            }
        if (st.LayerIota && ppd >= 6)
            foreach (var i in st.Iota.Groups.Where(x => !st.Iota.Sure.Contains(x.Ref)))
            {
                // il riquadro ufficiale quando è grande abbastanza da leggersi; il nome quando c'è posto, altrimenti solo il riferimento
                if (ppd >= 60 && i.Width < 40 && i.Width * ppd > 24) DrawBox(g, i, offs, Theme.WithAlpha(th.Dark ? 0xFFFDBA74 : 0xFFB45309, 130));
                if (ppd >= 18 && Put(i.Ref + " " + i.Name, i.Center, 9, th.Dark ? 0xFFFDBA74 : 0xFFB45309, veil, "IOTA " + i.Ref + ": " + i.Name, 3)) continue;
                Put(i.Ref, i.Center, 9, th.Dark ? 0xFFFDBA74 : 0xFFB45309, veil, "IOTA " + i.Ref + ": " + i.Name, 3);
            }
    }

    // ------------------------------------------------------------------ raster (notte, aurora)

    void DrawRaster(ICanvas g, AppState st, Theme th, DateTime utc)
    {
        const int step = 3;
        int w = Math.Max(1, (int)Math.Ceiling(Proj.Width / step)), h = Math.Max(1, (int)Math.Ceiling(Proj.Height / step));
        var key = string.Join("|", Proj.Kind, Proj.Home.Lat, Proj.Home.Lon, Proj.ViewCx.ToString("R", CultureInfo.InvariantCulture), Proj.ViewCy.ToString("R", CultureInfo.InvariantCulture),
            Proj.Scale.ToString("R", CultureInfo.InvariantCulture), w, h, st.LayerGreyline, st.LayerAurora, st.MapOtherHour, st.Aurora.Version, st.AuroraAlpha, utc.ToString("yyyyMMddHHmm"), th.Key,
            st.LayerCoverage, st.Coverage?.Version ?? 0, st.CoverageAlpha);
        if (key != _rasterKey || _raster == null)
        {
            var sub = Sun.Subsolar(utc);
            var px = new uint[w * h];
            uint night = th.Night & 0x00FFFFFF;
            double aMax = st.AuroraAlpha / 100.0;
            var cov = st.LayerCoverage ? st.Coverage : null;
            double cMax = st.CoverageAlpha / 100.0;
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    Proj.ToWorld(x * step + step / 2.0, y * step + step / 2.0, out var wx, out var wy);
                    if (!Proj.Inverse(wx, wy, out var lat, out var lon)) continue;
                    double a = 0; uint col = night; double r = 0, gg = 0, b = 0;
                    if (cov != null)
                    {
                        var (v, rel) = cov.At(lat, lon);
                        uint cc = CoverageColor(cov, v, rel, out var full);
                        if (cc != 0) { r = (cc >> 16) & 255; gg = (cc >> 8) & 255; b = cc & 255; a = cMax * full; }
                    }
                    if (st.LayerGreyline)
                    {
                        double el = Sun.Elevation(sub, lat, lon);
                        if (el < 0.0)
                        {
                            // la notte sopra la copertura
                            double na = 0.16 + 0.30 * Math.Min(1.0, -el / 18.0);
                            double nr = (night >> 16) & 255, ng = (night >> 8) & 255, nb = night & 255;
                            double ta = na + a * (1 - na);
                            if (ta > 0) { r = (nr * na + r * a * (1 - na)) / ta; gg = (ng * na + gg * a * (1 - na)) / ta; b = (nb * na + b * a * (1 - na)) / ta; }
                            a = ta;
                        }
                    }
                    if (st.LayerAurora && st.Aurora.Valid && !st.MapOtherHour)
                    {
                        double v = st.Aurora.At(lat, lon);
                        if (v >= 3)
                        {
                            // verde → giallo → rosso con la probabilità
                            double t = Math.Min(1.0, (v - 3) / 60.0);
                            double ar = t < 0.5 ? 40 + 2 * t * 215 : 255, ag = t < 0.5 ? 220 : 220 - (t - 0.5) * 2 * 180, ab = 60 * (1 - t);
                            double aa = Math.Min(1.0, 0.25 + v / 70.0) * aMax;
                            // composizione "sopra" la notte
                            double na = aa + a * (1 - aa);
                            if (na > 0)
                            {
                                r = (ar * aa + r * a * (1 - aa)) / na; gg = (ag * aa + gg * a * (1 - aa)) / na; b = (ab * aa + b * a * (1 - aa)) / na;
                                a = na;
                            }
                        }
                    }
                    if (a <= 0) continue;
                    px[y * w + x] = ((uint)(a * 255) << 24) | ((uint)r << 16) | ((uint)gg << 8) | (uint)b;
                }
            });
            _raster = px; _rw = w; _rh = h; _rasterKey = key;
        }
        g.DrawImage(_raster, _rw, _rh, 0, 0, _rw * step, _rh * step);
    }

    /// <summary>Verde tratteggiato: le linee a un'ora dal terminatore sul lato del giorno.</summary>
    public const uint HourLineColor = 0xFF2E9E4F;

    void DrawTerminator(ICanvas g, Theme th, DateTime utc, List<double> offs)
    {
        var sub = Sun.Subsolar(utc);
        // linee verdi: dove il Sole tramonta fra un'ora (terminatore di fra un'ora, lato ancora in luce)
        // e dove è sorto da un'ora (terminatore di un'ora fa, lato già in luce)
        var later = utc.AddHours(1); var earlier = utc.AddHours(-1);
        SunLine(g, Sun.Subsolar(later), sub, HourLineColor, L.F("Fra 1 ora qui tramonta il sole (alle {0} UTC)", later.ToString("HH:mm", CultureInfo.InvariantCulture)), offs, true);
        SunLine(g, Sun.Subsolar(earlier), sub, HourLineColor, L.F("Qui il sole è sorto 1 ora fa (alle {0} UTC)", earlier.ToString("HH:mm", CultureInfo.InvariantCulture)), offs, true);
        // terminatore di adesso
        SunLine(g, sub, null, Theme.WithAlpha(th.Terminator, 200), L.T("Terminatore: qui il sole sorge o tramonta adesso"), offs, false);
        // punto subsolare
        foreach (var off in offs)
        {
            Proj.Forward(sub.Lat, sub.Lon, out var x, out var y);
            var p = Proj.ToScreen(x + off, y);
            g.FillEllipse(p.X, p.Y, 6, 6, 0xFFFFC107);
            g.StrokeEllipse(p.X, p.Y, 6, 6, 0xFFB26A00, 1.2);
        }
    }

    /// <summary>Il cerchio a 90° dal punto subsolare <paramref name="ring"/>; con <paramref name="dayOnly"/> se ne tiene solo la parte
    /// dove adesso c'è luce (Sole sopra l'orizzonte rispetto a <paramref name="now"/>). Passando il mouse sulla linea esce il fumetto.</summary>
    void SunLine(ICanvas g, LatLon ring, LatLon? now, uint color, string tip, List<double> offs, bool dayOnly)
    {
        var runs = new List<List<LatLon>>();
        List<LatLon> cur = null;
        bool first = false, last = false;
        for (int az = 0; az <= 360; az++)
        {
            var p = Geo.Destination(ring, az, Math.PI / 2 * Geo.EarthKm);
            bool keep = !dayOnly || now == null || Sun.Elevation(now.Value, p.Lat, p.Lon) > 0;
            if (az == 0) first = keep;
            if (az == 360) last = keep;
            if (keep) { if (cur == null) { cur = new List<LatLon>(); runs.Add(cur); } cur.Add(p); }
            else cur = null;
        }
        // il primo e l'ultimo tratto sono lo stesso pezzo di cerchio (azimut 0 = 360): si uniscono
        if (runs.Count > 1 && first && last)
        {
            runs[runs.Count - 1].AddRange(runs[0].Skip(1));
            runs.RemoveAt(0);
        }
        foreach (var run in runs)
        {
            if (run.Count < 2) continue;
            foreach (var seg in Proj.ProjectLine(run))
                foreach (var off in offs)
                {
                    var pts = Proj.ToScreen(seg, off);
                    g.DrawPolyline(pts, color, 1.6, true);
                    for (int i = 0; i < pts.Length; i += 2)
                        Hits.Add(new HitArea { X = pts[i].X - 5, Y = pts[i].Y - 5, W = 10, H = 10, Text = tip });
                }
        }
    }

    // ------------------------------------------------------------------ KC2G

    void DrawKc2g(ICanvas g, AppState st, Theme th, List<double> offs)
    {
        var k = st.Kc2g;
        int alpha = (int)(st.Kc2gAlpha / 100.0 * 255);
        foreach (var c in k.Contours)
        {
            var col = Theme.WithAlpha(c.Color, alpha);
            foreach (var line in c.Lines)
            {
                foreach (var seg in Proj.ProjectLine(line))
                {
                    foreach (var off in offs)
                    {
                        var sp = Proj.ToScreen(seg, off);
                        g.DrawPolyline(sp, col, 1.6);
                        // etichetta al centro dei tratti lunghi
                        if (sp.Length > 40)
                        {
                            var m = sp[sp.Length / 2];
                            if (m.X > 0 && m.X < Proj.Width && m.Y > 0 && m.Y < Proj.Height)
                            {
                                var sz = g.MeasureText(c.Label, 10, true);
                                g.FillRoundRect(m.X - sz.X / 2 - 3, m.Y - sz.Y / 2 - 1, sz.X + 6, sz.Y + 2, 3, Theme.WithAlpha(0xFFFFFFFF, (int)(alpha * 0.85)));
                                g.DrawText(c.Label, m.X - sz.X / 2, m.Y - sz.Y / 2, 10, Theme.WithAlpha(c.Color, Math.Max(alpha, 200)), true);
                            }
                        }
                    }
                }
            }
        }
        foreach (var s in k.Stations)
        {
            foreach (var off in offs)
            {
                Proj.Forward(s.Pos.Lat, s.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (p.X < -10 || p.X > Proj.Width + 10 || p.Y < -10 || p.Y > Proj.Height + 10) continue;
                var txt = ((int)Math.Round(s.Value)).ToString(CultureInfo.InvariantCulture);
                var sz = g.MeasureText(txt, 9, true);
                double r = Math.Max(sz.X, sz.Y) / 2 + 3;
                g.FillEllipse(p.X, p.Y, r, r, Theme.WithAlpha(0xFFFFFFFF, (int)(alpha * (0.4 + 0.6 * s.Confidence))));
                g.StrokeEllipse(p.X, p.Y, r, r, Theme.WithAlpha(0xFF374151, alpha), 1);
                g.DrawText(txt, p.X - sz.X / 2, p.Y - sz.Y / 2, 9, Theme.WithAlpha(0xFF111827, Math.Max(alpha, 180)), true);
                Hits.Add(new HitArea { X = p.X - r, Y = p.Y - r, W = 2 * r, H = 2 * r, Text = L.F("KC2G ionosonda {0}: {1} {2:0.0} MHz (affidabilità {3:0.00})", s.Name, k.Metric == "fof2" ? "foF2" : "MUF(D)", s.Value, s.Confidence) });
            }
        }
    }

    // ------------------------------------------------------------------ ionosonde GIRO

    Dictionary<string, (double foF2, double foEs)> _ccir = new Dictionary<string, (double, double)>(); string _ccirKey = "";

    /// <summary>
    /// Etichette della MUF: per ogni zona del mondo la MUF mediana del percorso dalla mia stazione (la più alta fra i punti campione della
    /// zona) e la banda più alta che ci sta sotto. Nel suggerimento anche il campo dei valori e la frequenza ottima di lavoro (FOT, 85 %).
    /// </summary>
    void DrawMufZones(ICanvas g, PropCoverage cov, List<double> offs, List<(double x, double y, double w, double h)> placed)
    {
        var ci = CultureInfo.InvariantCulture;
        for (int z = 0; z < WorldZones.Names.Length; z++)
        {
            var vals = WorldZones.Points[z].Select(p => (p, v: cov.MufAt(p.Lat, p.Lon))).Where(t => !double.IsNaN(t.v)).OrderByDescending(t => t.v).ToList();
            if (vals.Count == 0) continue;
            double muf = vals[0].v;
            int b = -1; for (int i = 0; i < PropTable.BandMHz.Length; i++) if (PropTable.BandMHz[i] <= muf) b = i;
            string name = L.T(WorldZones.Short[z]), txt = muf.ToString("0.0", ci) + " MHz" + (b >= 0 ? " · " + PropTable.BandNames[b] : "");
            var s1 = g.MeasureText(name, 9, true); var s2 = g.MeasureText(txt, 11, true);
            double bw = Math.Max(s1.X, s2.X) + 14, bh = s1.Y + s2.Y + 5;
            foreach (var off in offs)
            {
                Proj.Forward(vals[0].p.Lat, vals[0].p.Lon, out var x, out var y);
                var q = Proj.ToScreen(x + off, y);
                if (q.X < 0 || q.X > Proj.Width || q.Y < 0 || q.Y > Proj.Height) continue;
                // se il posto è occupato si prova poco sopra e poco sotto
                foreach (double dy in new[] { 0, -bh - 3, bh + 3, -2 * bh - 6, 2 * bh + 6 })
                {
                    double bx = Math.Max(2, Math.Min(Proj.Width - bw - 2, q.X - bw / 2)), by = q.Y - bh / 2 + dy;
                    if (placed.Any(r => bx < r.x + r.w && bx + bw > r.x && by < r.y + r.h && by + bh > r.y)) continue;
                    placed.Add((bx, by, bw, bh));
                    g.FillRoundRect(bx, by, bw, bh, 4, 0xEEFFFFFF); g.StrokeRoundRect(bx, by, bw, bh, 4, 0xFF374151, 1);
                    g.FillRect(bx + 1, by + 4, 3, bh - 8, Step(muf, BandEdges, BandColors));
                    g.DrawText(name, bx + 8, by + 2, 9, 0xFF6B7280, true); g.DrawText(txt, bx + 8, by + 2 + s1.Y, 11, 0xFF111827, true);
                    Hits.Add(new HitArea { X = bx, Y = by, W = bw, H = bh, Text = L.T(WorldZones.Names[z]) + "\n" + L.F("MUF mediana del percorso, {0:00} UTC: da {1:0.0} a {2:0.0} MHz secondo il punto", cov.Hour, vals[vals.Count - 1].v, muf) + "\n" + L.F("Frequenza ottima di lavoro (85%): {0:0.0} MHz", muf * 0.85) });
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Ionosonde GIRO: triangolo col colore della foEs (grigio se la traccia Es non c'è o il dato è vecchio) e il suo valore; nel suggerimento
    /// anche foF2, MUF(3000) e il confronto con le mappe mensili CCIR.
    /// </summary>
    void DrawGiro(ICanvas g, AppState st, List<double> offs)
    {
        var now = DateTime.UtcNow; var ci = CultureInfo.InvariantCulture;
        double ssn = st.CurrentSsn(st.Prop, out _);
        string key = now.ToString("yyyyMMddHH") + "|" + ssn.ToString("0", ci);
        if (key != _ccirKey)
        {
            var m = new EsModel(now.Month, ssn, now.Hour + 0.5);
            _ccir = st.GiroNet.Stations.ToDictionary(x => x.Code, x => (m.FoF2(x.Pos), m.Median(x.Pos).Fo)); _ccirKey = key;
        }
        string F(double v) => double.IsNaN(v) ? "—" : v.ToString("0.0", ci);
        foreach (var s in st.GiroNet.Stations)
        {
            var r = s.Last;
            if (r == null || (now - r.Utc).TotalHours > 6) continue;
            bool fresh = s.Fresh, es = fresh && r.FoEs > 0;
            uint col = es ? Step(r.FoEs, FoEsEdges, FoEsColors) : 0xFFB8BEC8;
            foreach (var off in offs)
            {
                Proj.Forward(s.Pos.Lat, s.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (p.X < -10 || p.X > Proj.Width + 10 || p.Y < -10 || p.Y > Proj.Height + 10) continue;
                var tri = new[] { new P2(p.X, p.Y - 7), new P2(p.X + 7, p.Y + 5), new P2(p.X - 7, p.Y + 5) };
                g.FillPolygon(tri, col); g.StrokePolygon(tri, 0xFF374151, 1);
                if (es)
                {
                    var txt = F(r.FoEs); var sz = g.MeasureText(txt, 9, true);
                    g.FillRoundRect(p.X - sz.X / 2 - 2, p.Y + 6, sz.X + 4, sz.Y + 1, 2, 0xD9FFFFFF);
                    g.DrawText(txt, p.X - sz.X / 2, p.Y + 6, 9, 0xFF111827, true);
                }
                var c = _ccir[s.Code];
                string tip = L.F("Ionosonda GIRO {0} ({1}), {2:HH:mm} UTC: foEs {3} MHz (mediana del mese {4}), foF2 {5} MHz (mediana del mese {6}), MUF(3000) {7} MHz",
                                 s.Name, s.Code, r.Utc, F(r.FoEs), F(c.foEs), F(r.FoF2), F(c.foF2), F(r.Muf));
                if (!double.IsNaN(r.HEs)) tip += ", h'Es " + r.HEs.ToString("0", ci) + " km";
                if (!fresh) tip += " · " + L.T("dato vecchio, non usato");
                Hits.Add(new HitArea { X = p.X - 8, Y = p.Y - 8, W = 16, H = 24, Text = tip });
            }
        }
    }

    // ------------------------------------------------------------------ griglia

    void DrawGrid(ICanvas g, Theme th, List<double> offs)
    {
        // campi 20°×10°; quadrati 2°×1° quando la scala lo permette
        Proj.Forward(0, 2, out var ax, out _); Proj.Forward(0, 0, out var bx, out _);
        bool squares = Proj.Kind == ProjKind.Mercator ? Math.Abs(ax - bx) * Proj.Scale > 14 : Proj.Scale > 2500;
        var colF = Theme.WithAlpha(th.MapGrid, 200);
        var colS = Theme.WithAlpha(th.MapGrid, 90);
        double lonStep = squares ? 2 : 20, latStep = squares ? 1 : 10;
        for (double lon = -180; lon <= 180; lon += lonStep)
        {
            bool field = Math.Abs(lon % 20) < 1e-9;
            var pts = new List<LatLon>();
            for (double lat = -84; lat <= 84; lat += 2) pts.Add(new LatLon(lat, lon));
            foreach (var seg in Proj.ProjectLine(pts)) foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), field ? colF : colS, field ? 0.9 : 0.5);
        }
        for (double lat = -80; lat <= 80; lat += latStep)
        {
            bool field = Math.Abs(lat % 10) < 1e-9;
            var pts = new List<LatLon>();
            for (double lon = -180; lon <= 180; lon += 2) pts.Add(new LatLon(lat, lon));
            foreach (var seg in Proj.ProjectLine(pts)) foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), field ? colF : colS, field ? 0.9 : 0.5);
        }
        // etichette dei campi
        for (int fx = 0; fx < 18; fx++)
            for (int fy = 1; fy < 17; fy++)
            {
                var lbl = new string(new[] { (char)('A' + fx), (char)('A' + fy) });
                double lon = fx * 20 - 180 + 10, lat = fy * 10 - 90 + 5;
                foreach (var off in offs)
                {
                    Proj.Forward(lat, lon, out var x, out var y);
                    var p = Proj.ToScreen(x + off, y);
                    if (p.X < 0 || p.X > Proj.Width || p.Y < 0 || p.Y > Proj.Height) continue;
                    var sz = g.MeasureText(lbl, 11, true);
                    g.DrawText(lbl, p.X - sz.X / 2, p.Y - sz.Y / 2, 11, Theme.WithAlpha(th.MapGridLabel, 150), true);
                }
            }
    }

    static List<LatLon> SquareRing(double lon0, double lat0, double w, double h)
    {
        var r = new List<LatLon>();
        for (int i = 0; i <= 4; i++) r.Add(new LatLon(lat0, lon0 + w * i / 4));
        for (int i = 1; i <= 2; i++) r.Add(new LatLon(lat0 + h * i / 2, lon0 + w));
        for (int i = 3; i >= 0; i--) r.Add(new LatLon(lat0 + h, lon0 + w * i / 4));
        r.Add(new LatLon(lat0 + h / 2, lon0));
        return r;
    }

    void DrawSquares(ICanvas g, AppState st, Frame f, List<double> offs)
    {
        foreach (var si in f.Squares.Values)
        {
            if (!Locator.SquareOrigin(si.Grid, out var lon0, out var lat0)) continue;
            var ring = Proj.ProjectRing(SquareRing(lon0, lat0, 2, 1));
            if (ring == null) continue;
            var col = st.Lotw.ColorOf(si, f.SquaresGrey);
            foreach (var off in offs)
            {
                var sp = Proj.ToScreen(ring, off);
                var b = Box(sp);
                if (b.Item3 < 0 || b.Item1 > Proj.Width || b.Item4 < 0 || b.Item2 > Proj.Height) continue;
                g.FillPolygon(sp, col);
                if (b.Item3 - b.Item1 > 26)
                {
                    var sz = g.MeasureText(si.Grid, 9, false);
                    if (sz.X < b.Item3 - b.Item1 - 2)
                        g.DrawText(si.Grid, (b.Item1 + b.Item3) / 2 - sz.X / 2, (b.Item2 + b.Item4) / 2 - sz.Y / 2, 9, 0xC0000000, false);
                }
                var stato = L.T(f.SquaresGrey && si.AllHf ? "confermato su tutte le bande 80-10 m" : si.Lotw ? "confermato LoTW" : si.Qsl ? "confermato con QSL" : "lavorato, non confermato");
                Hits.Add(new HitArea { X = b.Item1, Y = b.Item2, W = b.Item3 - b.Item1, H = b.Item4 - b.Item2, Text = $"LoTW {si.Grid}: {si.Qsos} QSO, {stato}" });
            }
        }
    }

    void DrawPath(ICanvas g, LatLon a, LatLon b, uint col, List<double> offs)
    {
        var pts = Geo.GreatCircle(a, b, 48);
        foreach (var seg in Proj.ProjectLine(pts))
            foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), col, 1.5);
    }

    public const uint ColSP = 0xFF7B2CBF, ColLP = 0xFFE36414;

    /// <summary>Traiettoria breve (SP, linea piena) e lunga (LP, tratteggiata) dalla stazione di casa alla destinazione, con un
    /// segno sul punto, il nome, azimut e distanza; passando il mouse sulle linee esce il fumetto.</summary>
    void DrawSpLp(ICanvas g, AppState st, LatLon home, LatLon dx, string call, List<double> offs)
    {
        double km = Geo.DistKm(home, dx), az = Geo.Azimuth(home, dx);
        double circ = 2 * Math.PI * Geo.EarthKm, lpKm = circ - km, lpAz = (az + 180) % 360;
        string tipSp = L.F("SP (via breve) verso {0}: azimut {1:0}°, {2:N0} km", call, az, km);
        string tipLp = L.F("LP (via lunga) verso {0}: azimut {1:0}°, {2:N0} km", call, lpAz, lpKm);
        void Trace(double azim, double dist, uint col, bool dash, string tip)
        {
            int n = Math.Max(16, (int)(dist / 150));
            var pts = new List<LatLon>(n + 1);
            for (int i = 0; i <= n; i++) pts.Add(Geo.Destination(home, azim, dist * i / n));
            foreach (var seg in Proj.ProjectLine(pts))
                foreach (var off in offs)
                {
                    var sp = Proj.ToScreen(seg, off);
                    g.DrawPolyline(sp, Theme.WithAlpha(0xFFFFFFFF, 170), 4.2);
                    g.DrawPolyline(sp, col, 2.4, dash);
                    for (int i = 0; i < sp.Length; i += 2) Hits.Add(new HitArea { X = sp[i].X - 5, Y = sp[i].Y - 5, W = 10, H = 10, Text = tip });
                }
        }
        Trace(lpAz, lpKm, ColLP, true, tipLp);
        Trace(az, km, ColSP, false, tipSp);
        // segno sul punto ed etichetta
        foreach (var off in offs)
        {
            Proj.Forward(dx.Lat, dx.Lon, out var x, out var y);
            var p = Proj.ToScreen(x + off, y);
            if (p.X < 0 || p.X > Proj.Width || p.Y < 0 || p.Y > Proj.Height) continue;
            g.FillEllipse(p.X, p.Y, 7, 7, 0xFFFFFFFF);
            g.StrokeEllipse(p.X, p.Y, 7, 7, ColSP, 2);
            g.FillEllipse(p.X, p.Y, 3, 3, ColSP);
            var t0 = call;
            var t1 = L.F("SP {0:0}° · {1:N0} km", az, km);
            var t2 = L.F("LP {0:0}° · {1:N0} km", lpAz, lpKm);
            var s0 = g.MeasureText(t0, 11, true); var s1 = g.MeasureText(t1, 10, true); var s2 = g.MeasureText(t2, 10, true);
            double w = Math.Max(s0.X, Math.Max(s1.X, s2.X)) + 10, h = s0.Y + s1.Y + s2.Y + 7;
            double bx = Math.Max(2, Math.Min(p.X + 11, Proj.Width - w - 2)), by = p.Y + 11 + h > Proj.Height - 2 ? p.Y - 11 - h : p.Y + 11;
            _destBox.Add((bx, by, w, h)); _destBox.Add((p.X - 8, p.Y - 8, 16, 16));
            g.FillRoundRect(bx, by, w, h, 4, 0xEEFFFFFF);
            g.StrokeRoundRect(bx, by, w, h, 4, 0xFF9CA3AF, 1);
            g.DrawText(t0, bx + 5, by + 2, 11, 0xFF111827, true);
            g.DrawText(t1, bx + 5, by + 3 + s0.Y, 10, ColSP, true);
            g.DrawText(t2, bx + 5, by + 4 + s0.Y + s1.Y, 10, ColLP, true);
        }
    }

    readonly List<(double x, double y, double w, double h)> _destBox = new List<(double x, double y, double w, double h)>();

    void DrawQLog(ICanvas g, Frame f, List<double> offs)
    {
        foreach (var q in f.QLog)
        {
            uint col = q.Lotw ? 0xFF00AF00 : q.Qsl ? 0xFF1E5AFF : 0xFFFF8C00;
            foreach (var off in offs)
            {
                Proj.Forward(q.Pos.Lat, q.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (p.X < -5 || p.X > Proj.Width + 5 || p.Y < -5 || p.Y > Proj.Height + 5) continue;
                g.FillRect(p.X - 3, p.Y - 3, 6, 6, Theme.WithAlpha(col, 210));
                g.StrokePolygon(new[] { new P2(p.X - 3, p.Y - 3), new P2(p.X + 3, p.Y - 3), new P2(p.X + 3, p.Y + 3), new P2(p.X - 3, p.Y + 3) }, 0xFF1F2937, 0.8);
                Hits.Add(new HitArea { X = p.X - 4, Y = p.Y - 4, W = 8, H = 8, Dest = q.Call, Pos = q.Pos, Approx = q.Approx, Text = $"QLog {q.Call}: {q.Qsos} QSO ({q.Bands}){(q.Lotw ? ", LoTW" : q.Qsl ? ", QSL" : "")}{(q.Approx ? " — " + L.T("posizione del paese (cty.dat)") : "")}" });
            }
        }
    }

    void DrawAzimuthRing(ICanvas g, Theme th, P2 c, double rad)
    {
        // tacche ogni 10° e cardinali, distanze ogni 5000 km
        for (int az = 0; az < 360; az += 10)
        {
            double a = az * Geo.D2R;
            double l = az % 90 == 0 ? 10 : 5;
            g.DrawLine(c.X + Math.Sin(a) * rad, c.Y - Math.Cos(a) * rad, c.X + Math.Sin(a) * (rad + l), c.Y - Math.Cos(a) * (rad + l), th.MapCoast, 1);
            if (az % 30 == 0)
            {
                var t = az.ToString(CultureInfo.InvariantCulture) + "°";
                var sz = g.MeasureText(t, 10, false);
                g.DrawText(t, c.X + Math.Sin(a) * (rad + 20) - sz.X / 2, c.Y - Math.Cos(a) * (rad + 20) - sz.Y / 2, 10, th.Text, false);
            }
        }
        for (int km = 5000; km < 20000; km += 5000)
        {
            double r = km / (Math.PI * Geo.EarthKm) * rad;
            g.StrokeEllipse(c.X, c.Y, r, r, Theme.WithAlpha(th.MapGrid, 120), 0.8);
            g.DrawText(km.ToString("N0", CultureInfo.GetCultureInfo("it-IT")) + " km", c.X + 3, c.Y - r + 1, 9, Theme.WithAlpha(th.MapGridLabel, 220), false);
        }
    }

    // ------------------------------------------------------------------ nuvolette delle mie decodifiche

    static bool Overlaps(List<(double x, double y, double w, double h)> placed, double x, double y, double w, double h)
    {
        foreach (var r in placed) if (x < r.x + r.w && x + w > r.x && y < r.y + r.h && y + h > r.y) return true;
        return false;
    }

    /// <summary>Cerca un posto libero per un'etichetta w×h vicino al punto (sopra, sopra a destra, sopra a sinistra, a destra…).</summary>
    bool FindSpot(List<(double x, double y, double w, double h)> placed, P2 p, double w, double h, out double bx, out double by)
    {
        var cand = new[]
        {
            (p.X - w / 2, p.Y - h - 12), (p.X + 6, p.Y - h - 10), (p.X - w - 6, p.Y - h - 10), (p.X + 12, p.Y - h / 2),
            (p.X - w - 12, p.Y - h / 2), (p.X - w / 2, p.Y + 12), (p.X + 6, p.Y + 10), (p.X - w - 6, p.Y + 10),
            (p.X - w / 2, p.Y - h - 30), (p.X + 24, p.Y - h / 2), (p.X - w - 24, p.Y - h / 2), (p.X - w / 2, p.Y + 30),
        };
        foreach (var c in cand)
        {
            if (c.Item1 < 2 || c.Item2 < 2 || c.Item1 + w > Proj.Width - 2 || c.Item2 + h > Proj.Height - 2) continue;
            if (!Overlaps(placed, c.Item1, c.Item2, w, h)) { bx = c.Item1; by = c.Item2; return true; }
        }
        bx = by = 0;
        return false;
    }

    static P2 Nearest(double x, double y, double w, double h, P2 p)
    {
        double cx = Math.Max(x, Math.Min(x + w, p.X)), cy = Math.Max(y, Math.Min(y + h, p.Y));
        return new P2(cx, cy);
    }

    static string TuneTip(AppState st, double hz) => st.ClickTune && hz > 0 ? " · " + L.F("clic: radio su {0} kHz", SpotText.KHz(hz)) : "";

    /// <summary>Le stazioni che mi hanno sentito nell'ultima ora: solo un punto col colore dell'SNR, il resto nel suggerimento.</summary>
    void DrawHeard(ICanvas g, AppState st, Frame f, List<double> offs)
    {
        foreach (var s in f.Heard.Where(s => s.HasPos))
            foreach (var off in offs)
            {
                Proj.Forward(s.Pos.Lat, s.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (p.X < -6 || p.X > Proj.Width + 6 || p.Y < -6 || p.Y > Proj.Height + 6) continue;
                g.FillEllipse(p.X, p.Y, 5, 5, s.Snr.HasValue ? SnrColor(s.Snr.Value) : 0xFFFFFFFF);
                g.StrokeEllipse(p.X, p.Y, 5, 5, ColHeard, 1.8);
                Hits.Add(new HitArea
                {
                    X = p.X - 7, Y = p.Y - 7, W = 14, H = 14, Dest = s.Rx, Pos = s.Pos, Approx = s.PosApprox, Hz = SpotText.DialHz(s),
                    Text = L.F("mi sente {0}", s.Rx) + $" — {SnrScale.Text(s.Snr)} dB · {s.Band} {s.Mode} {s.FreqKHz.ToString("0.0", CultureInfo.InvariantCulture)} kHz · {SpotText.Source(s.Source)} · {s.Time:HH:mm} UTC · {s.Km:N0} km, az {s.Az:0}°"
                        + (s.PosApprox ? " · " + L.T("posizione del paese (cty.dat)") : "") + TuneTip(st, SpotText.DialHz(s)),
                });
            }
    }

    /// <summary>Le mie decodifiche: nuvoletta ovale con le bollicine, come in YA-GT.</summary>
    void DrawDecodes(ICanvas g, AppState st, Frame f, List<double> offs, List<(double x, double y, double w, double h)> placed)
    {
        foreach (var d in f.Decodes.OrderByDescending(x => x.Snr))
            foreach (var off in offs)
            {
                Proj.Forward(d.Pos.Lat, d.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (Proj.Kind == ProjKind.Azimuthal && Math.Sqrt(x * x + y * y) > 1.0001) continue;
                if (p.X < -5 || p.X > Proj.Width + 5 || p.Y < -5 || p.Y > Proj.Height + 5) continue;
                var fill = SnrColor(d.Snr);
                var fg = Lum(fill) > 150 ? 0xFF111827 : 0xFFFFFFFF;
                // rombo sul punto
                g.FillPolygon(new[] { new P2(p.X, p.Y - 5), new P2(p.X + 5, p.Y), new P2(p.X, p.Y + 5), new P2(p.X - 5, p.Y) }, fill);
                g.StrokePolygon(new[] { new P2(p.X, p.Y - 5), new P2(p.X + 5, p.Y), new P2(p.X, p.Y + 5), new P2(p.X - 5, p.Y) }, ColDecode, 1.4);
                var snr = SnrScale.Text(d.Snr);
                var sz1 = g.MeasureText(snr, 12, true);
                var sz2 = st.BubbleCalls ? g.MeasureText(d.Call, 9, false) : new P2(0, 0);
                double w = Math.Max(sz1.X, sz2.X) + 22, h = sz1.Y + (st.BubbleCalls ? sz2.Y : 0) + 8;
                var tip = $"{L.T("Mia decodifica")} {d.Call} — {snr} dB · {d.Band} {d.Mode} · {d.Time:HH:mm} UTC · {d.Km:N0} km, az {d.Az:0}° · \"{d.Message}\"" + (d.PosApprox ? " · " + L.T("posizione del paese (cty.dat)") : "");
                var g4 = Grid4(d.Grid, d.Pos, d.PosApprox);
                bool isNew = NewSquare(st, f, d.Call, g4, out var blink);
                if (isNew) tip += " · ★ " + L.F("quadrato nuovo {0}", g4);
                tip += TuneTip(st, d.DialHz) + " · " + L.T("doppio clic: chiama la stazione");
                if (!FindSpot(placed, p, w, h + 8, out var bx, out var by))
                {
                    Hits.Add(new HitArea { X = p.X - 6, Y = p.Y - 6, W = 12, H = 12, Text = tip, Call = d.Call, Dest = d.Call, Grid = g4, Pos = d.Pos, Approx = d.PosApprox, Hz = d.DialHz });
                    continue;
                }
                placed.Add((bx, by, w, h + 8));
                // la nuvoletta sta nella parte del riquadro lontana dal punto, le bollicine verso il punto
                bool above = by + (h + 8) / 2 < p.Y;
                double ey = above ? by : by + 8;
                var n = Nearest(bx, ey, w, h, p);
                for (int i = 1; i <= 2; i++)
                {
                    double t = i / 3.0;
                    double cx = p.X + (n.X - p.X) * t, cy = p.Y + (n.Y - p.Y) * t;
                    double r = 1.6 + i * 1.2;
                    g.FillEllipse(cx, cy, r, r, fill);
                    g.StrokeEllipse(cx, cy, r, r, ColDecode, 1.2);
                }
                if (blink && BlinkOn)
                {
                    g.FillEllipse(bx + w / 2, ey + h / 2, w / 2 + 5, h / 2 + 5, Theme.WithAlpha(ColNewSquare, 90));
                    g.StrokeEllipse(bx + w / 2, ey + h / 2, w / 2 + 5, h / 2 + 5, ColNewSquare, 3);
                }
                g.FillEllipse(bx + w / 2, ey + h / 2, w / 2, h / 2, fill);
                g.StrokeEllipse(bx + w / 2, ey + h / 2, w / 2, h / 2, ColDecode, 1.8);
                g.DrawText(snr, bx + (w - sz1.X) / 2, ey + 4, 12, fg, true);
                if (st.BubbleCalls) g.DrawText(d.Call, bx + (w - sz2.X) / 2, ey + 3 + sz1.Y, 9, fg, false);
                Hits.Add(new HitArea { X = bx, Y = ey, W = w, H = h, Text = tip, Call = d.Call, Dest = d.Call, Grid = g4, Pos = d.Pos, Approx = d.PosApprox, Hz = d.DialHz });
                Hits.Add(new HitArea { X = p.X - 6, Y = p.Y - 6, W = 12, H = 12, Text = tip, Call = d.Call, Dest = d.Call, Grid = g4, Pos = d.Pos, Approx = d.PosApprox, Hz = d.DialHz });
            }
    }

    // ------------------------------------------------------------------ legenda

    /// <summary>Colore dell'SNR: lo stesso della legenda, delle nuvolette e della copertura.</summary>
    public static uint SnrColor(double snr) =>
        snr >= 0 ? 0xFFD62839 : snr >= -6 ? 0xFFF08A3C : snr >= -12 ? 0xFFE8D24A : snr >= -17 ? 0xFF5BC07A : snr >= -21 ? 0xFF27A08A : 0xFF3B82C4;

    static string EsFrom(PropCoverage c) => " · " + (c.EsStations > 0 ? L.F("mediana del mese corretta con {0} ionosonde", c.EsStations) : L.T("mediana del mese, senza ionosonde"));

    void DrawLegend(ICanvas g, AppState st, Theme th, double width, double height)
    {
        var cv = st.LayerCoverage ? st.Coverage : null;
        // la scala dell'SNR serve con la copertura in SNR o con le decodifiche; le altre grandezze hanno la loro
        bool snrMap = st.LayerCoverage && (cv == null || cv.Kind == CoverageKind.Snr);
        bool heard = st.LayerHeard && !st.MapOtherHour, colors = snrMap || st.LayerDecodes || heard;
        var scale = cv == null ? new List<(uint col, string txt)>() : CoverageScale(cv);
        if (!st.LayerCoverage && !st.LayerDecodes && !st.LayerLotw && !heard) return;
        var items = new List<(uint col, string txt)>
        {
            (0xFFD62839, "≥ 0"), (0xFFF08A3C, "-1…-6"), (0xFFE8D24A, "-7…-12"), (0xFF5BC07A, "-13…-17"), (0xFF27A08A, "-18…-21"), (0xFF3B82C4, "< -21"),
        };
        string covText = "", covCorr = "", scaleTitle = "";
        if (st.LayerCoverage)
        {
            if (cv == null) covText = L.T("Copertura VOACAP: calcolo in corso…");
            else
            {
                string cond = cv.Mode + " " + cv.PowerW.ToString("0.#", CultureInfo.InvariantCulture) + " W, SSN " + cv.Ssn.ToString("0", CultureInfo.InvariantCulture);
                string req = (cv.ReqSnr >= 0 ? "+" : "") + cv.ReqSnr.ToString("0", CultureInfo.InvariantCulture);
                switch (cv.Kind)
                {
                    case CoverageKind.Snr: covText = L.F("Copertura VOACAP {0}, {1:00} UTC, {2}: SNR previsto dove si arriva a {3} dB", cv.Band, cv.Hour, cond, req); break;
                    case CoverageKind.Quality: scaleTitle = L.F("Qualità della propagazione in {0}", cv.Band); covText = L.F("{0:00} UTC, SSN {1:0}: che cosa passa con 100 W e un'antenna isotropa nella giornata mediana del mese", cv.Hour, cv.Ssn); break;
                    case CoverageKind.Reach:
                        scaleTitle = cv.Reverse ? L.F("Da dove mi arrivano in {0}", cv.Band) : L.F("Dove arrivo in {0}", cv.Band);
                        covText = L.F("{0:00} UTC, SSN {1:0}: {2}, {3:0.#} W, {4} ({5} dB)", cv.Hour, cv.Ssn, cv.Ant, cv.PowerW, cv.Mode, req); break;
                    case CoverageKind.Rel: scaleTitle = L.T("Affidabilità"); covText = L.F("VOACAP {0}, {1:00} UTC, {2}: giorni del mese in cui si arriva a {3} dB", cv.Band, cv.Hour, cond, req); break;
                    case CoverageKind.Best: scaleTitle = L.T("Banda migliore"); covText = L.F("VOACAP, {0:00} UTC, {1}: banda con l'affidabilità più alta", cv.Hour, cond); break;
                    case CoverageKind.Muf: scaleTitle = "MUF (MHz)"; covText = L.F("VOACAP, {0:00} UTC, SSN {1:0}: MUF mediana del percorso (quasi sempre strato F)", cv.Hour, cv.Ssn); break;
                    case CoverageKind.FoEs: scaleTitle = "foEs (MHz)"; covText = L.F("{0:00} UTC: foEs del luogo", cv.Hour) + EsFrom(cv); break;
                    case CoverageKind.EsMuf: scaleTitle = "MUF Es (MHz)"; covText = L.F("{0:00} UTC: MUF Es del percorso, fino a 3 salti", cv.Hour) + EsFrom(cv); break;
                    default: scaleTitle = "Es 50 MHz"; covText = L.F("{0:00} UTC: probabilità che lo strato Es apra i 50 MHz", cv.Hour) + EsFrom(cv); break;
                }
                if (st.CoverageBusy) covText += " · " + L.T("aggiornamento…");
            }
            if (cv != null && cv.AreaPairs > 0) covCorr = L.F("corretto con la media pesata di {0} coppie FT8 sentite dai dintorni", cv.AreaPairs);
            else if (cv != null && Math.Abs(cv.Corr) >= 0.5) covCorr = L.F(" · corretto di {0} dB con gli spot dell'ultima ora", (cv.Corr >= 0 ? "+" : "") + cv.Corr.ToString("0", CultureInfo.InvariantCulture)).Trim(' ', '·');
            if (st.MapOtherHour) covCorr = (covCorr == "" ? "" : covCorr + " · ") + L.T("altra ora: i dati in diretta (KC2G, ionosonde, aurora) sono nascosti");
        }
        // righe: titolo e scala dell'SNR, nuvolette, quadrati, copertura (con la correzione)
        double boxH = 6 + (scale.Count > 0 ? 32 : 0) + (colors ? 32 : 0) + (st.LayerDecodes || heard ? 16 : 0) + (st.LayerLotw ? 16 : 0) + (covText != "" ? 16 : 0) + (covCorr != "" ? 14 : 0);
        double boxW = 8;
        if (colors) foreach (var it in items) boxW += 14 + g.MeasureText(it.txt, 10, false).X + 8;
        double sw = 8; foreach (var it in scale) sw += 14 + g.MeasureText(it.txt, 10, false).X + 8;
        boxW = Math.Max(Math.Max(boxW, sw), 330);
        if (covText != "") boxW = Math.Max(boxW, Math.Max(g.MeasureText(covText, 10, false).X, g.MeasureText(covCorr, 10, false).X) + 14);
        double x = 10, y = height - 10 - boxH, ly = y + 3;
        g.FillRoundRect(x, y, boxW, boxH, 5, 0xE6FFFFFF);
        g.StrokeRoundRect(x, y, boxW, boxH, 5, 0xFFC3CBD5, 1);
        double cx = x + 6;
        void Scale(string title, List<(uint col, string txt)> list)
        {
            g.DrawText(title, cx, ly - 1, 10, 0xFF374151, true);
            ly += 16;
            foreach (var it in list)
            {
                g.FillRoundRect(cx, ly + 1, 11, 11, 2, it.col);
                g.DrawText(it.txt, cx + 14, ly, 10, 0xFF111827, false);
                cx += 14 + g.MeasureText(it.txt, 10, false).X + 8;
            }
            ly += 16; cx = x + 6;
        }
        if (scale.Count > 0) Scale(scaleTitle, scale);
        if (colors) Scale("SNR (dB, 2500 Hz)", items);
        if (st.LayerDecodes)
        {
            g.FillEllipse(cx + 7, ly + 6, 7, 5, 0xFFFFFFFF); g.StrokeEllipse(cx + 7, ly + 6, 7, 5, ColDecode, 1.6);
            g.DrawText(L.T("mie decodifiche (UDP)"), cx + 18, ly - 1, 10, 0xFF111827, false);
            cx += 30 + g.MeasureText(L.T("mie decodifiche (UDP)"), 10, false).X;
        }
        if (heard)
        {
            g.FillEllipse(cx + 6, ly + 6, 5, 5, 0xFFFFFFFF); g.StrokeEllipse(cx + 6, ly + 6, 5, 5, ColHeard, 1.8);
            g.DrawText(L.T("chi mi ha sentito nell'ultima ora"), cx + 16, ly - 1, 10, 0xFF111827, false);
        }
        if (st.LayerDecodes || heard) { ly += 16; cx = x + 6; }
        if (st.LayerLotw)
        {
            void Sq(uint col, string t) { t = L.T(t); g.FillRect(cx, ly + 1, 12, 10, col | 0x60000000); g.DrawText(t, cx + 16, ly - 1, 10, 0xFF111827, false); cx += 16 + g.MeasureText(t, 10, false).X + 10; }
            Sq(LotwLog.ColWorked, "lavorato"); Sq(LotwLog.ColLotw, "LoTW"); Sq(LotwLog.ColQsl, "QSL");
            if (st.Current.SquaresGrey) Sq(LotwLog.ColAllHf, "tutte 80-10 m");
            ly += 16; cx = x + 6;
        }
        if (covText != "") { g.DrawText(covText, cx, ly - 1, 10, 0xFF111827, false); ly += 14; }
        if (covCorr != "") g.DrawText(covCorr, cx, ly - 1, 10, 0xFF1F6FD1, false);
    }
}
