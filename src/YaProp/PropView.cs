using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace YaProp.Core.Gui;

/// <summary>Tabella della previsione disegnata da PropRenderer, con i suggerimenti al passaggio del mouse.</summary>
public sealed class PropControl : Control
{
    /// <summary>Che cosa si disegna: la tabella della previsione o l'attività FT8.</summary>
    public IPageRenderer Page = new PropRenderer();
    public AppState State;
    public Theme Th = YaProp.Core.Theme.Get("chiaro");
    string _hover = "";

    public PropControl() { ClipToBounds = true; }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (State == null) return;
        try { Page.Draw(new AvaloniaCanvas(context), State, Th, Bounds.Width, Bounds.Height); }
        catch (Exception ex) { ErrorLog.Write("disegno della previsione", ex); }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Page.Wheel(e.Delta.Y > 0 ? 1 : -1);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetPosition(this);
        for (int i = Page.Hits.Count - 1; i >= 0; i--)
            if (Page.Hits[i].Click != null && Page.Hits[i].Contains(pt.X, pt.Y)) { Page.Hits[i].Click(); InvalidateVisual(); return; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pt = e.GetPosition(this);
        string text = "";
        for (int i = Page.Hits.Count - 1; i >= 0; i--)
            if (Page.Hits[i].Contains(pt.X, pt.Y)) { text = Page.Hits[i].Text; break; }
        if (text == _hover) return;
        _hover = text;
        ToolTip.SetTip(this, text.Length > 0 ? text : null);
        ToolTip.SetIsOpen(this, text.Length > 0);
    }
}

/// <summary>
/// Linguetta "Propagazione (sperimentale)": destinazione in alto e tabella sotto. Le opzioni della stazione e del calcolo valgono per tutto il
/// programma: si costruiscono qui ma stanno nel fascione a sinistra (richiesta di IC8TEM, 22/12/2026).
/// </summary>
public sealed class PropView : DockPanel
{
    readonly AppState _st;
    readonly PropControl _table;
    TextBox _hb;
    readonly TextBox _req, _ssn, _power, _loc, _bearing;
    readonly TextBlock _ant, _destErr, _msg, _warn;
    readonly DispatcherTimer _timer;
    public bool Active;
    /// <summary>Station = l'essenziale, nel fascione; More e Calc = il resto, nelle linguette «Stazione» e «Previsione» delle Impostazioni.</summary>
    public readonly StackPanel Station = new StackPanel(), More = new StackPanel { Spacing = 4 }, Calc = new StackPanel { Spacing = 4 };
    Window Owner => TopLevel.GetTopLevel(More) as Window ?? TopLevel.GetTopLevel(Calc) as Window ?? TopLevel.GetTopLevel(Station) as Window;

    static double Num(string s, double def) =>
        double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;

    public PropView(AppState st, Theme th)
    {
        _st = st;
        var p = st.Prop;
        _table = new PropControl { State = st, Th = th };
        void Changed() { st.StationEdited(); _table.InvalidateVisual(); }
        TextBox Box(string text, double w, Action<string> set)
        {
            var b = new TextBox { Text = text, Width = w, FontSize = 12, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            b.LostFocus += (_, _) => set(b.Text);
            b.KeyDown += (_, e) => { if (e.Key == Key.Enter) set(b.Text); };
            return b;
        }
        TextBlock Lb(string t) { var l = Ui.Label(t, 12); l.Margin = new Thickness(8, 0, 3, 0); return l; }

        static WrapPanel Line(params Control[] cs) { var w = new WrapPanel { Orientation = Orientation.Horizontal }; foreach (var x in cs) w.Children.Add(x); return w; }
        void Row(params Control[] cs) => More.Children.Add(Line(cs));

        var bar = new WrapPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(Lb("Verso"));
        _destErr = Ui.Label("", 12, true, 0xFFB22222);
        _destErr.IsVisible = false;
        _loc = Box(st.DestName, 150, v =>
        {
            v = (v ?? "").Trim();
            if (!string.Equals(v, st.DestName, StringComparison.OrdinalIgnoreCase)) { st.SetDestText(v, out var err); _destErr.Text = err; }
            else _destErr.Text = "";
            _destErr.IsVisible = _destErr.Text != "";
            _table.InvalidateVisual();
        });
        _loc.Watermark = "locatore o nominativo";
        ToolTip.SetTip(_loc, "Locatore o nominativo della destinazione; si può anche cliccare un punto della mappa");
        bar.Children.Add(_loc);
        bar.Children.Add(_destErr);
        st.DestChanged += () => Dispatcher.UIThread.Post(() => { _loc.Text = st.DestName; _destErr.Text = ""; _destErr.IsVisible = false; });
        var way = Ui.Combo(new[] { "Via corta (SP)", "Via lunga (LP)", "SP e LP a confronto" }, p.Compare ? 2 : p.LongPath ? 1 : 0, i => { p.LongPath = i == 1; p.Compare = i == 2; Changed(); }, 175);
        ToolTip.SetTip(way, "Con «SP e LP a confronto» ogni casella mostra la via più favorevole; il triangolino arancio segna quelle in cui conviene la via lunga");
        bar.Children.Add(way);
        bar.Children.Add(Ui.Combo(new[] { "Io trasmetto", "Io ricevo" }, p.Reverse ? 1 : 0, i => { p.Reverse = i == 1; Changed(); }, 120));
        bar.Children.Add(Ui.Button("Ricalcola", () => { st.RequestProp(true); _table.InvalidateVisual(); }, true));
        bar.Children.Add(Ui.Button("Esporta per voacapl…", async () => await Export()));
        _msg = Ui.Label("", 12, false, Ui.Th.Muted);
        _msg.TextWrapping = TextWrapping.Wrap; _msg.MaxWidth = 700;
        bar.Children.Add(_msg);

        // --- la mia stazione
        Station.Children.Add(Ui.Section("La mia stazione"));
        _req = Box(p.ReqSnr.ToString("0.#", CultureInfo.InvariantCulture), 46, v => { p.ReqSnr = Num(v, p.ReqSnr); Changed(); });
        var mode = Ui.Combo(PropSettings.Modes, p.Mode, i => { if (i == p.Mode) return; p.Mode = i; p.ReqSnr = PropSettings.ModeSnr[i]; _req.Text = p.ReqSnr.ToString("0.#", CultureInfo.InvariantCulture); Changed(); }, 75);
        ToolTip.SetTip(_req, "SNR in 2500 Hz, come in WSJT-X: FT8 -21, FT4 -17, CW -15, SSB +3");
        _power = Box(p.PowerW.ToString("0.#", CultureInfo.InvariantCulture), 56, v => { p.PowerW = Math.Max(0.1, Num(v, p.PowerW)); Changed(); });
        _ssn = Box(p.SsnManual.ToString("0", CultureInfo.InvariantCulture), 46, v => { p.SsnManual = Math.Max(0, Math.Min(300, Num(v, p.SsnManual))); Changed(); });
        ToolTip.SetTip(_ssn, "SSN manuale (usato anche se gli indici in rete non sono raggiungibili)");

        ComboBox model = null; bool fill = false;
        model = Ui.Combo(YaProp.Core.Prop.AntChoices.List(), YaProp.Core.Prop.AntChoices.Index(p), i =>
        {
            if (fill || !YaProp.Core.Prop.AntChoices.Set(p, i)) return;
            if (p.AntModel == YaProp.Core.Prop.AntModels.File && string.IsNullOrWhiteSpace(p.AntFile)) _ = PickAntenna();
            if (p.AntModel == YaProp.Core.Prop.AntModels.Nec && YaProp.Core.Prop.NecLobes.All.Count == 0) NecDialog();
            ShowAnt(); Changed();
        }, 190);
        _fillModels = () => { fill = true; Ui.Refill(model, YaProp.Core.Prop.AntChoices.List(), YaProp.Core.Prop.AntChoices.Index(p)); fill = false; };
        ToolTip.SetTip(model, "Antenne pronte calcolate sul suolo scelto (o sul terreno vero), un file d'antenna VOACAP oppure l'isotropa. Le Yagi hanno le correnti delle impedenze mutue; Moxon, quad e delta sono modelli semplificati.");
        Station.Children.Add(Line(Lb("Antenna"), model));
        var hb = _hb = Box(p.AntHeight.ToString("0.#", CultureInfo.InvariantCulture), 46, v => { p.AntHeight = Math.Max(0, Math.Min(300, Num(v, p.AntHeight))); Changed(); });
        ToolTip.SetTip(hb, "Altezza sul suolo: del centro (dipolo, Yagi, Moxon, loop), del vertice (V invertita) o della base (verticali, 0 = a terra con i radiali)");
        Station.Children.Add(Line(Lb("altezza (m)"), hb, Lb("Modo"), mode));
        Station.Children.Add(Line(Lb("Potenza (W)"), _power));
        Row(Lb("Suolo"), Ui.Combo(YaProp.Core.Prop.AntModels.GroundNames, p.Ground, i => { p.Ground = i; Changed(); }, 120));
        Row(Ui.Button("Per banda…", () => BandDialog()), Ui.Button("File VOACAP…", async () => await PickAntenna()), Ui.Button("Lobi di YA-NEC…", NecDialog));
        // le antenne di VOACAP (itshfbc/antennas di voacapl) già dentro il programma
        var lib = YaProp.Core.Prop.VoaLibrary.All;
        if (lib.Count > 0)
        {
            int sel = 0;
            for (int i = 0; i < lib.Count; i++) if (string.Equals(lib[i].Name, p.VoaLibName, StringComparison.OrdinalIgnoreCase)) sel = i + 1;
            var libCombo = Ui.Combo(new[] { "Antenne di VOACAP…" }.Concat(lib.Select(a => a.ToString())).ToArray(), sel, i =>
            {
                if (i <= 0) return;
                p.VoaLibName = lib[i - 1].Name;
                if (p.AntModel != YaProp.Core.Prop.AntModels.VoaLib) model.SelectedIndex = YaProp.Core.Prop.AntModels.VoaLib;
                else { ShowAnt(); Changed(); }
            }, 230);
            ToolTip.SetTip(libCombo, "Le antenne che vengono con VOACAP (cartelle default e samples di itshfbc/antennas): cortine CCIR, rombiche, log-periodiche, verticali, dipoli, Yagi… calcolate con le routine di voacapl per ogni MHz da 2 a 30");
            More.Children.Add(libCombo);
        }
        st.StationChanged += () => Dispatcher.UIThread.Post(() =>
        {
            mode.SelectedIndex = p.Mode; _fillModels();
            _req.Text = p.ReqSnr.ToString("0.#", CultureInfo.InvariantCulture); _power.Text = p.PowerW.ToString("0.#", CultureInfo.InvariantCulture); hb.Text = p.AntHeight.ToString("0.#", CultureInfo.InvariantCulture);
            ShowAnt();
        });
        _ant = Ui.Label("", 11, false, Ui.Th.Muted);
        _ant.TextWrapping = TextWrapping.Wrap; _ant.Margin = new Thickness(8, 0, 4, 2);
        Station.Children.Add(_ant);
        More.Children.Add(Ui.Check("Rotativa (punta la stazione)", p.AntRotating, v => { p.AntRotating = v; Changed(); }, "Per le antenne direttive: se spenta, vale la direzione fissa scritta accanto"));
        _bearing = Box(p.AntBearing.ToString("0", CultureInfo.InvariantCulture), 46, v => { p.AntBearing = ((Num(v, p.AntBearing) % 360) + 360) % 360; Changed(); });
        Row(Lb("direzione fissa (°)"), _bearing);
        Row(Lb("SNR richiesto (dB)"), _req);
        Row(Lb("Rumore"), Ui.Combo(PropSettings.NoiseNames, p.Noise, i => { p.Noise = i; Changed(); }, 120));
        More.Children.Add(Ui.Check("Terreno reale (HFTA, Copernicus GLO-30)", p.Terrain, v => { p.Terrain = v; Changed(); },
            "Angoli di partenza dalla posizione vera: il calcolo del terreno di YA-NEC (alla HFTA) sul profilo Copernicus GLO-30 verso la stazione, per tutte le antenne pronte e per i lobi di YA-NEC"));
        var tl = Box(p.TerrainLoc, 96, v => { p.TerrainLoc = (v ?? "").Trim(); Changed(); });
        tl.Watermark = st.MyLoc;
        ToolTip.SetTip(tl, "Locatore a 8 o 10 caratteri (es. JN70CN83CL): il profilo del terreno parte da qui; vuoto = il locatore della stazione");
        Row(Lb("locatore preciso dell'antenna"), tl);
        // con il locatore corto il terreno parte dal centro di un rettangolo di chilometri: si dice (Claude, 22/12/2026)
        _warn = Ui.Label("⚠ Scrivi il locatore preciso dell'antenna, a 8 o 10 caratteri: con 6 il punto può cadere a chilometri di distanza, anche in mare.", 11, false, 0xFFB45309);
        _warn.TextWrapping = TextWrapping.Wrap; _warn.Margin = new Thickness(8, 0, 4, 2);
        Station.Children.Add(_warn);
        Row(Ui.Button("Terreno e lobi…", () => ShowTerrain(false)), Ui.Button("Orizzonte…", () => ShowTerrain(true)));

        // --- previsione
        Calc.Children.Add(Line(Lb("SSN"), Ui.Combo(new[] { "Automatico (eSSN KC2G o GIRO)", "Manuale" }, p.SsnMode == "manual" ? 1 : 0, i => { p.SsnMode = i == 1 ? "manual" : "auto"; Changed(); }, 260), _ssn));
        Calc.Children.Add(Ui.Check("Correggi con gli spot", p.Nowcast, v => { p.Nowcast = v; Changed(); }, "Confronta la previsione con gli spot dell'ultima ora e corregge le ore vicine all'adesso"));
        ShowAnt();

        var top = new Border
        {
            Background = Ui.B(Ui.Th.Bar), BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(6, 3),
            Child = bar
        };
        SetDock(top, Avalonia.Controls.Dock.Top);
        Children.Add(top);
        Children.Add(_table);

        st.PropUpdated += () => Dispatcher.UIThread.Post(() => _table.InvalidateVisual());
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => { if (Active) { st.RequestProp(); _table.InvalidateVisual(); } };
        _timer.Start();
    }

    /// <summary>Finestra del terreno: profilo e lobo, oppure l'orizzonte a 360 gradi.</summary>
    public void ShowTerrain(bool horizon)
    {
        if (Owner is Window o) new TerrainWindow(_st, _table.Th, () => { _st.StationEdited(); _table.InvalidateVisual(); }, horizon).Show(o);
    }

    Action _fillModels;

    public void ShowAnt()
    {
        _ant.Text = AntText();
        if (_st.Prop.AntModel == YaProp.Core.Prop.AntModels.Nec && _st.CoverageBand >= 0 && YaProp.Core.Prop.NecLobes.Of(_st.Prop.NecName).All(n => n.Band != _st.CoverageBand)) _ant.Text += (_ant.Text == "" ? "" : " · ") + "⚠ " + _st.Prop.AntText(_st.CoverageBand); _ant.IsVisible = _ant.Text != "";
        _hb.IsEnabled = !YaProp.Core.Prop.NecText.FixedHeight(_st.Prop);
        _warn.IsVisible = _st.Prop.Terrain && (_st.Prop.TerrainLoc ?? "").Trim().Length < 8;
    }

    void NecDialog()
    {
        if (Owner is Window o)
            new NecWindow(() => { _fillModels(); ShowAnt(); _st.StationEdited(); _table.InvalidateVisual(); }).ShowDialog(o);
    }

    async Task Export()
    {
        var t = _st.PropResult;
        var top = Owner;
        if (top == null) return;
        if (t == null || t.Error != "") { ToolTip.SetTip(_table, L.T("Prima scegli una stazione o scrivi un locatore.")); ToolTip.SetIsOpen(_table, true); return; }
        var f = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = L.T("Esporta il file d'ingresso per voacapl / VOACAP"), SuggestedFileName = "voacapx.dat", DefaultExtension = "dat",
        });
        var path = f?.TryGetLocalPath();
        if (path == null) return;
        try
        {
            File.WriteAllText(path, VoacapDeck.Build(t, _st.MyCall));
            File.WriteAllText(Path.ChangeExtension(path, ".voa"), VoacapDeck.BuildVoa(t, _st.MyCall));
            string msg = L.F("Salvati {0} (voacapl: in itshfbc/run, poi voacapl ~/itshfbc) e {1} (VOACAP per Windows).", Path.GetFileName(path), Path.GetFileName(Path.ChangeExtension(path, ".voa")));
            if (t.MyAnt != null)
            {
                var antPath = Path.Combine(Path.GetDirectoryName(path) ?? "", VoacapDeck.AntFileOut);
                _msg.Text = L.T("aggiornamento…");
                File.WriteAllText(antPath, await Task.Run(() => VoacapDeck.BuildAntFile(t)));
                msg += " " + L.F("Copia {0} (la mia antenna verso questa stazione, tipo 14) in itshfbc/antennas/user.", VoacapDeck.AntFileOut);
            }
            _msg.Text = msg;
        }
        catch (Exception ex) { _msg.Text = "⚠ " + ex.Message; }
    }

    public void SetTheme(Theme th) { _table.Th = th; _table.InvalidateVisual(); }

    string AntText()
    {
        var p = _st.Prop;
        var parts = new List<string>();
        if (p.AntModel == YaProp.Core.Prop.AntModels.File) parts.Add(string.IsNullOrWhiteSpace(p.AntFile) ? L.T("nessun file scelto") : Path.GetFileName(p.AntFile));
        if (p.AntModel == YaProp.Core.Prop.AntModels.VoaLib) parts.Add(YaProp.Core.Prop.VoaLibrary.Find(p.VoaLibName)?.Name ?? L.T("scegli l'antenna di VOACAP"));
        if (p.AntModel == YaProp.Core.Prop.AntModels.Nec) parts.Add(YaProp.Core.Prop.NecLobes.All.Count == 0 ? L.T("nessun lobo di YA-NEC importato") : YaProp.Core.Prop.NecText.Bands(p));
        if (p.PerBand) parts.Add(L.T("antenne per banda"));
        return string.Join(" · ", parts);
    }

    /// <summary>Apre la finestra delle antenne per banda senza bloccare (per la prova automatica) e la restituisce.</summary>
    public Window TourBandDialog() => BandDialog(false);

    /// <summary>Finestra delle antenne per banda: per ogni banda il modello e l'altezza, oppure "come la mia antenna".</summary>
    Window BandDialog(bool modal = true)
    {
        var p = _st.Prop;
        var w = new Window
        {
            Title = L.T("Antenne per banda"), Width = 746, SizeToContent = SizeToContent.Height, CanResize = true, Icon = Ui.WindowIcon(),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Th.Page),
        };
        var names = new[] { "come la mia antenna" }.Concat(YaProp.Core.Prop.AntModels.Names).ToArray();
        int nb = PropTable.BandNames.Length;
        var combos = new ComboBox[nb]; var boxes = new TextBox[nb]; var dirs = new ComboBox[nb]; var azs = new TextBox[nb];
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("60,220,Auto,70,206,64"), Margin = new Thickness(0, 4) };
        for (int b = 0; b < nb; b++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            bool own = p.BandOwnModel(b);
            var (m, h) = p.BandAnt(b);
            var lb = Ui.Label(PropTable.BandNames[b], 12, true);
            var cb = Ui.Combo(names, own ? m + 1 : 0, _ => { }, 210);
            var hl = Ui.Label("altezza (m)", 12); hl.Margin = new Thickness(6, 0, 4, 0);
            var tb = new TextBox { Text = h.ToString("0.#", CultureInfo.InvariantCulture), Width = 60, FontSize = 12, Margin = new Thickness(2) };
            Grid.SetRow(lb, b); Grid.SetRow(cb, b); Grid.SetRow(hl, b); Grid.SetRow(tb, b);
            Grid.SetColumn(cb, 1); Grid.SetColumn(hl, 2); Grid.SetColumn(tb, 3);
            grid.Children.Add(lb); grid.Children.Add(cb); grid.Children.Add(hl); grid.Children.Add(tb);
            // fissa o rotativa, banda per banda (richiesta di IK6BFH, 30/12/2026)
            var az = new TextBox { Text = p.BandDir(b).Bearing.ToString("0", CultureInfo.InvariantCulture), Width = 56, FontSize = 12, Margin = new Thickness(2), IsVisible = p.BandDirChoice(b) == 2 };
            ToolTip.SetTip(az, L.T("Direzione fissa dell'antenna, in gradi da nord"));
            var dir = Ui.Combo(new[] { "direzione: come la mia", "rotativa", "fissa, gradi:" }, p.BandDirChoice(b), i => az.IsVisible = i == 2, 202);
            Grid.SetRow(dir, b); Grid.SetRow(az, b); Grid.SetColumn(dir, 4); Grid.SetColumn(az, 5);
            grid.Children.Add(dir); grid.Children.Add(az);
            combos[b] = cb; boxes[b] = tb; dirs[b] = dir; azs[b] = az;
        }
        var ok = Ui.Button("OK", () =>
        {
            for (int b = 0; b < nb; b++)
            {
                int sel = combos[b].SelectedIndex;
                double h = Math.Max(0, Math.Min(300, Num(boxes[b].Text, p.AntHeight)));
                p.BandAnts[b] = PropSettings.BandText(sel <= 0 ? -1 : sel - 1, h, dirs[b].SelectedIndex, Num(azs[b].Text, p.AntBearing));
            }
            w.Close();
            ShowAnt();
            _st.StationEdited(); _table.InvalidateVisual();
        }, true);
        var all = Ui.Button("Tutte come la mia antenna", () => { foreach (var c in combos.Concat(dirs)) c.SelectedIndex = 0; });
        var cancel = Ui.Button("Annulla", () => w.Close());
        var note = Ui.Label("Ogni antenna si considera accordata sulla sua banda. Il file VOACAP è quello scelto con \"File VOACAP…\"; il suolo e il terreno reale valgono per tutte.", 11, false, Ui.Th.Muted);
        note.TextWrapping = TextWrapping.Wrap;
        w.Content = new StackPanel
        {
            Margin = new Thickness(14), Spacing = 8,
            Children = { note, grid, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 6, Children = { all, cancel, ok } } }
        };
        Ui.Translate(w);
        var owner = Owner as Window;
        if (owner != null && modal) w.ShowDialog(owner); else if (owner != null) w.Show(owner); else w.Show();
        return w;
    }

    async Task PickAntenna()
    {
        var top = Owner;
        if (top == null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("File d'antenna VOACAP (tipo 11, 13 o 14)"), AllowMultiple = false,
            FileTypeFilter = new[] { FilePickerFileTypes.All },
        });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (path == null) return;
        _st.Prop.AntFile = path;
        _st.Prop.AntModel = YaProp.Core.Prop.AntModels.File;
        ShowAnt();
        _st.StationEdited();
    }
}
