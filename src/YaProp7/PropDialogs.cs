using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using YaProp.Core.Prop;

namespace YaProp.Core.Win7;

/// <summary>I due indirizzi di cluster scritti dall'utente.</summary>
public sealed class OwnClusterForm : Form
{
    public OwnClusterForm(AppState st)
    {
        W.Dialog(this, "Indirizzi miei");
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var a = new TextBox[2]; var c = new TextBox[2];
        for (int i = 0; i < 2; i++)
        {
            p.Controls.Add(W.Label(L.F("Indirizzo mio {0}", i + 1) + "  (host:porta)", true));
            a[i] = new TextBox { Text = st.OwnAddress[i], Width = 420, Font = W.Ui };
            p.Controls.Add(a[i]);
            p.Controls.Add(W.Label("comandi dopo il collegamento, separati da ;"));
            c[i] = new TextBox { Text = st.OwnCommands[i], Width = 420, Font = W.Ui };
            p.Controls.Add(c[i]);
        }
        p.Controls.Add(W.Note("Il collegamento usa il tuo nominativo. Nei comandi puoi scrivere per esempio set/skimmer o set/ft8, secondo il programma del nodo.", 420));
        var err = W.Label("", true, 0xFFB22222);
        p.Controls.Add(err);
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.Add(W.Button("Salva", () =>
        {
            for (int i = 0; i < 2; i++)
            {
                var t = a[i].Text.Trim();
                if (t != "" && !ClusterCatalog.SplitAddress(t, out _, out _)) { err.Text = L.F("Indirizzo non valido: {0}", t); return; }
            }
            for (int i = 0; i < 2; i++) { st.OwnAddress[i] = a[i].Text.Trim(); st.OwnCommands[i] = c[i].Text.Trim(); }
            st.SetCluster(st.ClusterId);
            Close();
        }, true));
        row.Controls.Add(W.Button("Annulla", Close));
        p.Controls.Add(row);
        Controls.Add(p);
        W.Translate(this);
    }
}

/// <summary>L'elenco dei gruppi IOTA: lo scarica l'utente da iota-world.org e lo indica qui.</summary>
public sealed class IotaForm : Form
{
    public IotaForm(AppState st)
    {
        W.Dialog(this, "Elenco IOTA");
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var state = W.Label("", true); var err = W.Label("", true, 0xFFB22222); err.MaximumSize = new Size(460, 0);
        void Fill() => state.Text = st.Iota.Groups.Count > 0 ? L.F("Elenco caricato: {0} gruppi", st.Iota.Groups.Count) : L.T("Nessun elenco caricato");
        Fill();
        p.Controls.Add(W.Note("L'elenco ufficiale è di iota-world.org, per uso personale non commerciale: per questo non è dentro il programma. Scarica dalla pagina il file dei gruppi (groups.json) e scegli qui dove l'hai salvato.", 460));
        p.Controls.Add(state); p.Controls.Add(err);
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        row.Controls.Add(W.Button("Apri la pagina", () => W.Open(IotaDb.DownloadPage)));
        row.Controls.Add(W.Button("Scegli groups.json…", () =>
        {
            using (var d = new OpenFileDialog { Title = "groups.json", Filter = "JSON (*.json)|*.json|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                err.Text = st.Iota.Import(d.FileName); Fill();
            }
        }, true));
        row.Controls.Add(W.Button("Chiudi", Close));
        p.Controls.Add(row);
        Controls.Add(p);
        W.Translate(this);
    }
}

/// <summary>I lobi importati da YA-NEC: elenco, importazione, eliminazione.</summary>
public sealed class NecForm : Form
{
    public NecForm(Action changed)
    {
        W.Dialog(this, "Lobi di YA-NEC");
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var list = new ListBox { Size = new Size(560, 170), Font = W.Ui, HorizontalScrollbar = true };
        var msg = W.Label("", true, 0xFFB22222); msg.MaximumSize = new Size(560, 0);
        int pol = 0;
        void Fill()
        {
            list.Items.Clear();
            foreach (var n in NecLobes.All)
                list.Items.Add(PropTable.BandNames[n.Band] + "  ·  " + (double.IsNaN(n.AzDeg) ? "" : n.AzDeg.ToString("0", CultureInfo.InvariantCulture) + "°  ·  ") + L.T(n.Vertical ? "Verticale" : "Orizzontale") + "  ·  " + n.Title);
        }
        Fill();
        p.Controls.Add(W.Note("In YA-NEC: Terreno reale, Calcola, «Esporta CSV». Un file per banda; per un'antenna fissa conviene un file per ogni direzione che interessa. All'azimut del file si usa il lobo così com'è; agli altri azimut, con il terreno reale acceso, si rifà il calcolo del terreno partendo dal lobo in spazio libero.", 560));
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.Add(W.Label("Polarizzazione dei file da importare"));
        row.Controls.Add(W.Combo(new[] { "Orizzontale", "Verticale" }, 0, i => pol = i, 110));
        row.Controls.Add(W.Button("Importa CSV…", () =>
        {
            using (var d = new OpenFileDialog { Title = L.T("Lobi esportati da YA-NEC (Terreno reale, «Esporta CSV»)"), Filter = "CSV (*.csv)|*.csv|*.*|*.*", Multiselect = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var errs = new List<string>();
                foreach (var f in d.FileNames) { var e = NecLobes.Import(f, pol == 1); if (e != "") errs.Add(Path.GetFileName(f) + ": " + e); }
                msg.Text = string.Join("\n", errs);
                Fill(); changed();
            }
        }, true));
        row.Controls.Add(W.Button("Togli", () => { int i = list.SelectedIndex; if (i < 0) return; NecLobes.Remove(NecLobes.All[i]); Fill(); changed(); }));
        p.Controls.Add(row); p.Controls.Add(list); p.Controls.Add(msg);
        p.Controls.Add(W.Button("Chiudi", Close));
        Controls.Add(p);
        W.Translate(this);
    }
}

/// <summary>Terreno e lobi: profilo Copernicus e diagramma verticale verso un azimut.</summary>
public sealed class TerrainForm : Form
{
    sealed class Plot : Control
    {
        public TerrainView View; public HorizonView Around; public bool Horizon, Busy; public Theme Th;
        public Plot() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            try { if (Horizon) HorizonRenderer.Draw(new GdiCanvas(e.Graphics), Around, Busy, Th, ClientSize.Width, ClientSize.Height); else TerrainRenderer.Draw(new GdiCanvas(e.Graphics), View, Busy, Th, ClientSize.Width, ClientSize.Height); } catch (Exception ex) { ErrorLog.Write("disegno del terreno", ex); }
        }
    }

    public TerrainForm(AppState st, Theme th, Action changed, bool horizon = false)
    {
        Text = "Terreno e lobi"; Icon = W.AppIcon(); Font = W.Ui; BackColor = W.C(W.Th.Page);
        StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(860, 600); MinimumSize = new Size(560, 460); ShowInTaskbar = false;
        var ci = CultureInfo.InvariantCulture;
        var plot = new Plot { Th = th, Dock = DockStyle.Fill, Horizon = horizon };
        int band = st.CoverageBand < 0 ? 5 : st.CoverageBand; double az = double.NaN; int run = 0;
        var bAz = new TextBox { Width = 50, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
        var bSite = new TextBox { Width = 56, Font = W.Ui, Margin = new Padding(3, 4, 3, 3), Text = double.IsNaN(st.Prop.TerrainSite) ? "" : st.Prop.TerrainSite.ToString("0", ci) };
        async void Go()
        {
            int me = ++run; plot.Busy = true; plot.Invalidate();
            if (plot.Horizon)
            {
                HorizonView o;
                try { o = await HorizonView.ComputeAsync(st, band, CancellationToken.None); } catch (Exception ex) { ErrorLog.Write("orizzonte", ex); o = new HorizonView { Error = ex.Message }; }
                if (me != run || IsDisposed) return;
                plot.Around = o; plot.Busy = false; plot.Invalidate();
                return;
            }
            TerrainView v;
            try { v = await TerrainView.ComputeAsync(st, band, az, CancellationToken.None); } catch (Exception ex) { ErrorLog.Write("terreno e lobi", ex); v = new TerrainView { Error = ex.Message }; }
            if (me != run || IsDisposed) return;
            plot.View = v; plot.Busy = false; bAz.Text = v.Az.ToString("0", ci); plot.Invalidate();
        }
        double Num(string t) => double.TryParse((t ?? "").Trim().Replace(',', '.'), NumberStyles.Float, ci, out var v) ? v : double.NaN;
        void Apply()
        {
            az = Num(bAz.Text);
            double q = Num(bSite.Text);
            if (!q.Equals(st.Prop.TerrainSite)) { st.Prop.TerrainSite = q; st.SaveSettings(); changed(); }
            Go();
        }
        foreach (var b in new[] { bAz, bSite }) b.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Apply(); e.SuppressKeyPress = true; } };
        var tip = new ToolTip();
        tip.SetToolTip(bSite, L.T("Quota del punto dove sta l'antenna, in metri sul mare: da scrivere se Copernicus sbaglia (tetto, ciglio di una scogliera). Vuoto = quella di Copernicus. Vale per tutti i calcoli."));
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = W.C(W.Th.Bar), Padding = new Padding(4, 2, 4, 2) };
        bar.Controls.Add(W.Label("Banda")); bar.Controls.Add(W.Combo(PropTable.BandNames, band, i => { band = i; Apply(); }, 70));
        bar.Controls.Add(W.Label("Azimut (°)")); bar.Controls.Add(bAz);
        bar.Controls.Add(W.Button("Verso la destinazione", () => { bAz.Text = ""; Apply(); }));
        bar.Controls.Add(W.Label("Quota del sito (m)")); bar.Controls.Add(bSite);
        bar.Controls.Add(W.Button("Calcola", Apply, true));
        bar.Controls.Add(W.Check("Orizzonte a 360°", horizon, v => { plot.Horizon = v; Go(); }, tip, "Angolo coperto dal terreno in tutte le direzioni, con i monti fino a 100 km, e quanto toglie verso ogni zona del mondo"));
        Controls.Add(plot); Controls.Add(bar);
        W.Translate(this);
        Shown += (_, _) => Go();
    }
}
