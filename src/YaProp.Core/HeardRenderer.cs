// Linguetta «Chi mi sente» (richiesta di IK6BFH, 30/12/2026): le stazioni che hanno ricevuto il mio nominativo nell'ultima ora, da
// PSKReporter, Reverse Beacon Network e cluster, con l'SNR previsto accanto a quello ricevuto. Uguale nelle due versioni.
using System.Globalization;

namespace YaProp.Core;

public sealed class HeardRenderer : IPageRenderer
{
    public List<HitArea> Hits { get; } = new List<HitArea>();
    /// <summary>Dopo il clic su una stazione, scelta come destinazione (la finestra può aprire un'altra linguetta).</summary>
    public Action Chosen;
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    int _sort, _first, _rows = 1, _count; bool _down = true;

    static readonly string[] Heads = { "UTC", "Stazione", "Banda", "Modo", "kHz", "SNR", "Previsto", "km", "Azimut", "Locatore", "Fonte" };
    static readonly double[] Widths = { 58, 112, 58, 56, 78, 58, 74, 74, 68, 82, 104 };

    public void Wheel(int steps) { _first = Math.Max(0, Math.Min(Math.Max(0, _count - _rows), _first - 3 * steps)); }

    static IComparable Key(AppState st, SpotItem s, int col)
    {
        switch (col)
        {
            case 1: return s.Rx;
            case 2: return Bands.Order(s.Band);
            case 3: return s.Mode;
            case 4: return s.FreqKHz;
            case 5: return s.Snr ?? -999;
            case 6: { double p = st.PredictedSnr(s); return double.IsNaN(p) ? -999 : p; }
            case 7: return s.HasPos ? s.Km : -1;
            case 8: return s.HasPos ? s.Az : -1;
            case 9: return s.RxGrid;
            case 10: return s.Source;
            default: return s.Time;
        }
    }

    public void Draw(ICanvas g, AppState st, Theme th, double w, double h)
    {
        Hits.Clear();
        g.FillRect(0, 0, w, h, th.Page);
        var now = DateTime.UtcNow;
        var list = st.HeardMe(now);
        list = (_down ? list.OrderByDescending(s => Key(st, s, _sort)) : list.OrderBy(s => Key(st, s, _sort))).ThenByDescending(s => s.Time).ToList();
        _count = list.Count;
        double x0 = 12, y = 8;
        g.DrawText(L.F("Chi ha ricevuto {0} nell'ultima ora{1}: {2} stazioni", st.MyCall, st.BandFilter == "" ? "" : " · " + st.BandFilter, list.Count), x0, y, 13, th.Text, true);
        y += 20;
        g.DrawText(L.T("Clic su una stazione: diventa la destinazione della previsione. Clic su un'intestazione: ordina. «Previsto» è l'SNR di VOACAP sullo stesso percorso, in 2500 Hz."), x0, y, 11, th.Muted);
        y += 18;
        if (!st.SrcRbn)
        {
            string t = L.T("Per i rapporti in CW accendi la Reverse Beacon Network (clic qui)");
            g.DrawText(t, x0, y, 11, th.Accent, true); var m = g.MeasureText(t, 11, true);
            Hits.Add(new HitArea { X = x0, Y = y, W = m.X, H = 16, Text = L.T("telnet.reversebeacon.net porte 7000 (CW/RTTY) e 7001 (FT8/FT4)"), Click = () => st.TurnOnRbn() });
            y += 18;
        }
        y += 4;
        if (list.Count == 0)
        {
            g.DrawText(st.SrcPsk || st.SrcRbn || st.SrcDm4x || st.SrcCl2 ? L.T("Nessuno ti ha ancora segnalato: trasmetti qualche CQ e aspetta qualche minuto.") : L.T("Nessuna fonte di spot accesa: si scelgono in Impostazioni › Spot e cluster."), x0, y, 12, th.Muted);
            return;
        }
        double x = x0;
        for (int c = 0; c < Heads.Length; c++)
        {
            int col = c;
            g.DrawText(L.T(Heads[c]) + (c == _sort ? _down ? " ▼" : " ▲" : ""), x + 4, y, 11, c == _sort ? th.Accent : th.Muted, true);
            Hits.Add(new HitArea { X = x, Y = y - 2, W = Widths[c], H = 18, Text = L.T("Ordina per questa colonna"), Click = () => { if (_sort == col) _down = !_down; else { _sort = col; _down = col != 1 && col != 2; } _first = 0; } });
            x += Widths[c];
        }
        double tw = Widths.Sum(); y += 18;
        const double rowH = 20;
        _rows = Math.Max(1, (int)((h - y - 22) / rowH));
        _first = Math.Max(0, Math.Min(Math.Max(0, list.Count - _rows), _first));
        for (int r = 0; r < _rows && _first + r < list.Count; r++)
        {
            var s = list[_first + r]; double ry = y + r * rowH;
            if (r % 2 == 1) g.FillRect(x0, ry, tw, rowH, th.Dark ? 0xFF0F192B : 0xFFF7F8FB);
            if (st.DestName == s.Rx) g.StrokeRoundRect(x0, ry, tw, rowH, 3, th.Accent, 1.5);
            double p = st.PredictedSnr(s);
            var v = new[]
            {
                s.Time.ToString("HH:mm", Ci), s.Rx, s.Band, s.Mode, s.FreqKHz > 0 ? s.FreqKHz.ToString("0.0", Ci) : "", SnrScale.Text(s.Snr),
                double.IsNaN(p) ? "" : SpotText.Pred(p), s.HasPos ? (s.PosApprox ? "~" : "") + s.Km.ToString("N0", L.Culture) : "",
                s.HasPos ? (s.PosApprox ? "~" : "") + s.Az.ToString("0", Ci) + "°" : "", s.RxGrid, SpotText.Source(s.Source),
            };
            x = x0;
            for (int c = 0; c < v.Length; c++)
            {
                if (c == 5 && s.Snr.HasValue) g.FillRoundRect(x + 2, ry + 2, Widths[c] - 14, rowH - 4, 3, Theme.WithAlpha(MapRenderer.SnrColor(s.Snr.Value), 90));
                if (c == 2) g.FillEllipse(x + 1, ry + rowH / 2, 3, 3, MapRenderer.BandColors[Math.Max(0, Math.Min(MapRenderer.BandColors.Length - 1, Array.IndexOf(ActivityStore.BandList, s.Band)))]);
                g.DrawText(v[c], x + 6, ry + 3, 11.5, c == 6 ? th.Muted : th.Text, c == 1 || c == 5);
                x += Widths[c];
            }
            string tip = s.Rx + " · " + s.Band + " " + s.Mode + " · " + SpotText.Age(s.Time) + (s.PosApprox ? " · " + L.T("posizione del paese (cty.dat)") : "")
                + (s.Source == "RBN" && s.Mode == "CW" ? " · " + L.T("in CW la RBN dà l'SNR sul rumore del ricevitore, non in 2500 Hz: non si confronta col previsto") : "");
            Hits.Add(new HitArea { X = x0, Y = ry, W = tw, H = rowH, Text = tip, Click = s.HasPos ? () => { st.SetDest(s.Rx, s.Pos, s.PosApprox); Chosen?.Invoke(); } : (Action)null });
        }
        if (list.Count > _rows)
            g.DrawText(L.F("Righe {0}-{1} di {2}: con la rotella si scorre", _first + 1, Math.Min(list.Count, _first + _rows), list.Count), x0, y + _rows * rowH + 4, 10, th.Muted);
    }
}
