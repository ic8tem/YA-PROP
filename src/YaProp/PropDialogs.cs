using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using YaProp.Core.Prop;

namespace YaProp.Core.Gui;

/// <summary>I due indirizzi di cluster scritti dall'utente.</summary>
public sealed class OwnClusterWindow : Window
{
    public OwnClusterWindow(AppState st)
    {
        Title = "Indirizzi miei"; Width = 480; SizeToContent = SizeToContent.Height; CanResize = false; Icon = Ui.WindowIcon();
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Th.Page);
        var err = Ui.Label("", 12, true, 0xFFB22222);
        var a = new TextBox[2]; var c = new TextBox[2];
        var p = new StackPanel { Margin = new Thickness(16), Spacing = 6 };
        for (int i = 0; i < 2; i++)
        {
            p.Children.Add(Ui.Label(L.F("Indirizzo mio {0}", i + 1), 12, true));
            a[i] = new TextBox { Text = st.OwnAddress[i], Watermark = "host:porta", FontSize = 12 };
            c[i] = new TextBox { Text = st.OwnCommands[i], Watermark = "comandi dopo il collegamento, separati da ;", FontSize = 12 };
            p.Children.Add(a[i]); p.Children.Add(c[i]);
        }
        p.Children.Add(Ui.Label("Il collegamento usa il tuo nominativo. Nei comandi puoi scrivere per esempio set/skimmer o set/ft8, secondo il programma del nodo.", 11, false, Ui.Th.Muted));
        p.Children.Add(err);
        var ok = Ui.Button("Salva", () =>
        {
            for (int i = 0; i < 2; i++)
            {
                var t = (a[i].Text ?? "").Trim();
                if (t != "" && !ClusterCatalog.SplitAddress(t, out _, out _)) { err.Text = L.F("Indirizzo non valido: {0}", t); return; }
            }
            for (int i = 0; i < 2; i++) { st.OwnAddress[i] = (a[i].Text ?? "").Trim(); st.OwnCommands[i] = (c[i].Text ?? "").Trim(); }
            st.SetCluster(st.ClusterId);
            Close();
        }, true);
        p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { Ui.Button("Annulla", Close), ok } });
        Content = p;
        Ui.Translate(this);
    }
}

/// <summary>Elenco dei gruppi IOTA: dove si scarica e quale file scegliere.</summary>
public sealed class IotaWindow : Window
{
    public IotaWindow(AppState st)
    {
        Title = "Elenco IOTA"; Width = 500; SizeToContent = SizeToContent.Height; CanResize = false; Icon = Ui.WindowIcon();
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Th.Page);
        var state = Ui.Label("", 12, true); var err = Ui.Label("", 12, true, 0xFFB22222);
        void Show() => state.Text = st.Iota.Groups.Count > 0 ? L.F("Elenco caricato: {0} gruppi", st.Iota.Groups.Count) : L.T("Nessun elenco caricato");
        Show();
        Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 8,
            Children =
            {
                Ui.Label("L'elenco ufficiale è di iota-world.org, per uso personale non commerciale: per questo non è dentro il programma. Scarica dalla pagina il file dei gruppi (groups.json) e scegli qui dove l'hai salvato.", 12, false, Ui.Th.Muted),
                state, err,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                    Children =
                    {
                        Ui.Button("Apri la pagina", async () => { try { await Launcher.LaunchUriAsync(new Uri(IotaDb.DownloadPage)); } catch (Exception ex) { err.Text = ex.Message; } }),
                        Ui.Button("Scegli groups.json…", async () =>
                        {
                            var f = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "groups.json", FileTypeFilter = new[] { new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } }, FilePickerFileTypes.All } });
                            var path = f.FirstOrDefault()?.TryGetLocalPath();
                            if (path != null) { err.Text = st.Iota.Import(path); Show(); }
                        }, true),
                        Ui.Button("Chiudi", Close),
                    }
                }
            }
        };
        Ui.Translate(this);
    }
}

/// <summary>I lobi importati da YA-NEC: elenco, importazione, eliminazione.</summary>
public sealed class NecWindow : Window
{
    public NecWindow(Action changed)
    {
        Title = "Lobi di YA-NEC"; Width = 620; SizeToContent = SizeToContent.Height; CanResize = false; Icon = Ui.WindowIcon();
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Th.Page);
        var list = new ListBox { Height = 190, FontSize = 12 };
        var msg = Ui.Label("", 12, true, 0xFFB22222);
        int pol = 0;
        void Fill()
        {
            list.Items.Clear();
            foreach (var n in NecLobes.All) list.Items.Add(new ListBoxItem { Content = NecText(n), Tag = n, Padding = new Thickness(6, 3) });
        }
        Fill();
        var imp = Ui.Button("Importa CSV…", async () =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = L.T("Lobi esportati da YA-NEC (Terreno reale, «Esporta CSV»)"), AllowMultiple = true, FileTypeFilter = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv", "*.CSV" } }, FilePickerFileTypes.All } });
            var errs = new List<string>();
            foreach (var f in files) { var path = f.TryGetLocalPath(); if (path == null) continue; var e = NecLobes.Import(path, pol == 1); if (e != "") errs.Add(Path.GetFileName(path) + ": " + e); }
            msg.Text = string.Join("\n", errs);
            Fill(); changed();
        }, true);
        var del = Ui.Button("Togli", () => { if (list.SelectedItem is ListBoxItem { Tag: NecLobe n }) { NecLobes.Remove(n); Fill(); changed(); } });
        Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 8,
            Children =
            {
                Ui.Label("In YA-NEC: Terreno reale, Calcola, «Esporta CSV». Un file per banda; per un'antenna fissa conviene un file per ogni direzione che interessa. All'azimut del file si usa il lobo così com'è; agli altri azimut, con il terreno reale acceso, si rifà il calcolo del terreno partendo dal lobo in spazio libero.", 11, false, Ui.Th.Muted),
                new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Polarizzazione dei file da importare", 12), Ui.Combo(new[] { "Orizzontale", "Verticale" }, 0, i => pol = i, 130), imp, del } },
                list, msg,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { Ui.Button("Chiudi", Close) } },
            }
        };
        Ui.Translate(this);
    }

    static string NecText(NecLobe n) => PropTable.BandNames[n.Band] + "  ·  " + (double.IsNaN(n.AzDeg) ? "" : n.AzDeg.ToString("0", CultureInfo.InvariantCulture) + "°  ·  ") + L.T(n.Vertical ? "Verticale" : "Orizzontale") + "  ·  " + n.Title;
}

/// <summary>Terreno e lobi: profilo Copernicus e diagramma verticale verso un azimut.</summary>
public sealed class TerrainWindow : Window
{
    sealed class Plot : Control
    {
        public TerrainView View; public HorizonView Around; public bool Horizon, Busy; public Theme Th;
        public override void Render(DrawingContext c)
        {
            try { if (Horizon) HorizonRenderer.Draw(new AvaloniaCanvas(c), Around, Busy, Th, Bounds.Width, Bounds.Height); else TerrainRenderer.Draw(new AvaloniaCanvas(c), View, Busy, Th, Bounds.Width, Bounds.Height); } catch (Exception ex) { ErrorLog.Write("disegno del terreno", ex); }
        }
    }

    public TerrainWindow(AppState st, Theme th, Action changed, bool horizon = false)
    {
        Title = "Terreno e lobi"; Width = 860; Height = 640; Icon = Ui.WindowIcon();
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Th.Page);
        var ci = CultureInfo.InvariantCulture;
        var plot = new Plot { Th = th, ClipToBounds = true, Horizon = horizon };
        int band = st.CoverageBand < 0 ? 5 : st.CoverageBand; double az = double.NaN; int run = 0;
        var bAz = new TextBox { Width = 56, FontSize = 12, Margin = new Thickness(2) };
        var bSite = new TextBox { Width = 60, FontSize = 12, Margin = new Thickness(2), Watermark = "auto", Text = double.IsNaN(st.Prop.TerrainSite) ? "" : st.Prop.TerrainSite.ToString("0", ci) };
        async void Go()
        {
            int me = ++run; plot.Busy = true; plot.InvalidateVisual();
            if (plot.Horizon)
            {
                HorizonView o;
                try { o = await HorizonView.ComputeAsync(st, band, CancellationToken.None); } catch (Exception ex) { ErrorLog.Write("orizzonte", ex); o = new HorizonView { Error = ex.Message }; }
                if (me != run) return;
                plot.Around = o; plot.Busy = false; plot.InvalidateVisual();
                return;
            }
            TerrainView v = null;
            try { v = await TerrainView.ComputeAsync(st, band, az, CancellationToken.None); } catch (Exception ex) { ErrorLog.Write("terreno e lobi", ex); v = new TerrainView { Error = ex.Message }; }
            if (me != run) return;
            plot.View = v; plot.Busy = false; bAz.Text = v.Az.ToString("0", ci); plot.InvalidateVisual();
        }
        double Num(string t) => double.TryParse((t ?? "").Trim().Replace(',', '.'), NumberStyles.Float, ci, out var v) ? v : double.NaN;
        void Apply()
        {
            az = Num(bAz.Text);
            double q = Num(bSite.Text);
            if (!q.Equals(st.Prop.TerrainSite)) { st.Prop.TerrainSite = q; st.SaveSettings(); changed(); }
            Go();
        }
        foreach (var b in new[] { bAz, bSite }) b.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Apply(); };
        TextBlock Lb(string t) { var l = Ui.Label(t, 12); l.Margin = new Thickness(8, 0, 3, 0); return l; }
        ToolTip.SetTip(bSite, "Quota del punto dove sta l'antenna, in metri sul mare: da scrivere se Copernicus sbaglia (tetto, ciglio di una scogliera). Vuoto = quella di Copernicus. Vale per tutti i calcoli.");
        var bar = new WrapPanel
        {
            Children =
            {
                Lb("Banda"), Ui.Combo(PropTable.BandNames, band, i => { band = i; Apply(); }, 90), Lb("Azimut (°)"), bAz,
                Ui.Button("Verso la destinazione", () => { bAz.Text = ""; Apply(); }), Lb("Quota del sito (m)"), bSite, Ui.Button("Calcola", Apply, true),
                Ui.Check("Orizzonte a 360°", horizon, v => { plot.Horizon = v; Go(); }, "Angolo coperto dal terreno in tutte le direzioni, con i monti fino a 100 km, e quanto toglie verso ogni zona del mondo"),
            }
        };
        var top = new Border { Background = Ui.B(Ui.Th.Bar), Padding = new Thickness(6, 4), Child = bar };
        DockPanel.SetDock(top, Dock.Top);
        Content = new DockPanel { Children = { top, plot } };
        Ui.Translate(this);
        Opened += (_, _) => Go();
    }
}
