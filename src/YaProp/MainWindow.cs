using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace YaProp.Core.Gui;

/// <summary>Finestra principale: barra in alto, livelli e fonti a sinistra, mappa al centro, stato in basso.</summary>
public sealed class MainWindow : Window
{
    readonly AppState _st;
    readonly MapControl _map;
    readonly TextBlock _status, _conn, _hover, _clock;
    readonly DispatcherTimer _tick;
    ComboBox _lotwTag;
    CheckBox _udpBox;
    PropView _propView;
    TabControl _tabs;
    Window _tourWin;
    LayoutTransformControl _scale;

    public MainWindow(AppState st)
    {
        _st = st;
        Title = $"YA-PROP {AppState.FullVersion} — {st.MyCall} {st.MyLoc}";
        Icon = Ui.WindowIcon();
        Width = 1340; Height = 700; MinWidth = 900; MinHeight = 560; Ui.FitToScreen(this);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.B(Ui.Th.Page);
        if (Environment.GetEnvironmentVariable("YAPROP_MAXIMIZED") == "1") WindowState = WindowState.Maximized;

        _map = new MapControl { State = st, MapTheme = YaProp.Core.Theme.Get(st.ThemeKey) };
        _status = Ui.Label("", 11, false, Ui.Th.Muted);
        _conn = Ui.Label("", 11, false, Ui.Th.Text);
        _hover = Ui.Label("", 11, false, Ui.Th.Text);
        _clock = Ui.Label("", 11, true, Ui.Th.Text);
        _map.HoverChanged += t => _hover.Text = t;
        _map.CallRequested += t => { _hover.Text = "▶ " + t; ToolTip.SetTip(_map, t); ToolTip.SetIsOpen(_map, true); };

        var root = new DockPanel();
        var top = BuildToolbar();
        DockPanel.SetDock(top, Avalonia.Controls.Dock.Top); root.Children.Add(top);
        var bottom = new Border
        {
            Background = Ui.B(Ui.Th.Bar), BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(8, 3, 8, 10),
            // la riga del mouse (locatore, coordinate, distanza) sta in cima alla barra: non finisce sotto il bordo della finestra
            Child = new StackPanel { Children = { _hover, new DockPanel { Children = { Docked(_clock, Avalonia.Controls.Dock.Right), Docked(ReconnectButton(st), Avalonia.Controls.Dock.Right), _conn } }, _status } }
        };
        DockPanel.SetDock(bottom, Avalonia.Controls.Dock.Bottom); root.Children.Add(bottom);
        // fascione delle opzioni: si allarga e si stringe trascinando il bordo, e la larghezza si ricorda
        var left = new Border
        {
            Background = Ui.B(Ui.Th.Panel),
            Child = new ScrollViewer { Content = BuildLayers(), Padding = new Thickness(10, 4, 14, 10) }
        };
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions { new ColumnDefinition(new GridLength(st.PanelWidth > 0 ? st.PanelWidth : 290)) { MinWidth = 200, MaxWidth = 700 }, new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) { MinWidth = 300 } } };
        var split = new GridSplitter { Width = 5, Background = Ui.B(Ui.Th.Line), ResizeDirection = GridResizeDirection.Columns, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.SizeWestEast) };
        ToolTip.SetTip(split, "Trascina per allargare o stringere le opzioni; doppio clic: larghezza di serie");
        split.DragCompleted += (_, _) => { st.PanelWidth = (int)body.ColumnDefinitions[0].ActualWidth; st.SaveSettings(); };
        split.DoubleTapped += (_, _) => { body.ColumnDefinitions[0].Width = new GridLength(290); st.PanelWidth = 0; st.SaveSettings(); };
        Grid.SetColumn(split, 1); body.Children.Add(left); body.Children.Add(split);
        root.Children.Add(body);
        // al centro due linguette: la mappa e la previsione verso la destinazione (sperimentale)
        var prop = _propView = new PropView(st, YaProp.Core.Theme.Get(st.ThemeKey));
        var tabs = _tabs = new TabControl { Padding = new Thickness(0), Margin = new Thickness(0) };
        tabs.Items.Add(new TabItem { Header = L.T("Mappa"), FontSize = 13, Content = new Border { Child = _map, BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0) } });
        tabs.Items.Add(new TabItem { Header = L.T("Propagazione (sperimentale)"), FontSize = 13, Content = prop });
        _atlas = new PropControl
        {
            State = st, Th = YaProp.Core.Theme.Get(st.ThemeKey),
            Page = new YaProp.Core.Prop.AtlasRenderer { OpenBand = b => { _cover.IsChecked = true; _st.CoverageKindSel = _st.AtlasKind; SelectKind(); _bandCombo.SelectedItem = b; _tabs.SelectedIndex = 0; _st.RequestCoverage(); } }
        };
        _activity = new PropControl { State = st, Th = YaProp.Core.Theme.Get(st.ThemeKey), Page = new ActivityRenderer() };
        tabs.Items.Add(new TabItem { Header = L.T("Attività FT8"), FontSize = 13, Content = _activity });
        tabs.Items.Add(new TabItem { Header = L.T("Mappe per banda"), FontSize = 13, Content = _atlas });
        tabs.SelectionChanged += (_, _) => { prop.Active = tabs.SelectedIndex == 1; st.SetAtlas(tabs.SelectedIndex == 3); if (prop.Active) st.RequestProp(); };
        _propView = prop;
        Grid.SetColumn(tabs, 2); body.Children.Add(tabs);
        // grandezza dell'interfaccia (80-150%, Inter a 8 punti al 100%): tutta la finestra in scala, mappa compresa
        _scale = new LayoutTransformControl { LayoutTransform = new ScaleTransform(st.UiFactor, st.UiFactor), Child = root };
        Content = _scale;

        st.Updated += () => Dispatcher.UIThread.Post(() => { _map.InvalidateVisual(); SyncHour(); if (_activity.IsEffectivelyVisible) _activity.InvalidateVisual(); if (_atlas.IsEffectivelyVisible) _atlas.InvalidateVisual(); _status.Text = st.StatusText(); });
        st.ConnectionsChanged += () => Dispatcher.UIThread.Post(() => _conn.Text = st.ConnectionsText());
        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        Opened += (_, _) =>
        {
            st.Start(); _conn.Text = st.ConnectionsText();
            if (!string.IsNullOrEmpty(st.UpdateMessage)) _hover.Text = "YA-PROP " + st.UpdateMessage;
        };
        st.UdpProblems += r => Dispatcher.UIThread.Post(() => { try { new UdpCheckWindow(st, r).ShowDialog(this); } catch { } });
        Updater.Ready += v => Dispatcher.UIThread.Post(() =>
        {
            var w = new Window
            {
                Title = L.T("YA-PROP — aggiornamento"), Width = 420, Height = 160, CanResize = false, Icon = Ui.WindowIcon(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Th.Page),
            };
            var ok = Ui.Button("OK", () => w.Close(), true);
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            w.Content = new StackPanel
            {
                Margin = new Thickness(16), Spacing = 12,
                Children = { Ui.Label(L.F("È stata installata la versione {0} di YA-PROP.\nEntra in funzione al prossimo avvio del programma.", v), 13), ok }
            };
            w.ShowDialog(this);
        });
        // Windows: setup della versione nuova scaricato e controllato con la firma: si chiede se installarlo subito
        // avviso del setup pronto: dal controllo automatico non ruba la tastiera (non si attiva) e Invio vale "Più tardi";
        // dal pulsante "Controlla adesso" viene davanti (base comune IC8TEM, V2)
        Updater.SetupReady += (v, pkg, manual) => Dispatcher.UIThread.Post(() =>
        {
            var w = new Window
            {
                Title = L.T("YA-PROP — aggiornamento"), Width = 460, Height = 190, CanResize = false, Icon = Ui.WindowIcon(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Th.Page),
                ShowActivated = manual, Topmost = false,
            };
            var yes = Ui.Button("Installa adesso", () =>
            {
                w.Close();
                if (Updater.RunSetup(pkg)) Close();
            });
            var no = Ui.Button("Più tardi", () => w.Close(), true);
            no.IsDefault = true; no.IsCancel = true;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { no, yes } };
            var msg = Ui.Label(L.F("È pronta la versione {0} di YA-PROP (setup scaricato e controllato con la firma).\nChiudo YA-PROP e la installo adesso? Impostazioni e dati restano.", v), 13);
            msg.TextWrapping = TextWrapping.Wrap;
            w.Content = new StackPanel { Margin = new Thickness(16), Spacing = 12, Children = { msg, row } };
            Ui.Translate(w);
            if (manual) w.ShowDialog(this); else w.Show(this);
        });
        Ui.Translate(this);
        StartTour();
    }

    PropControl _activity;

    static string L_F(string f, params object[] a) => YaProp.Core.L.F(f, a);

    static Control Docked(Control c, Avalonia.Controls.Dock d) { DockPanel.SetDock(c, d); return c; }

    /// <summary>Riconnetti (base comune IC8TEM, V4): riapre subito PSKReporter, RBN e i cluster (gli spot per la correzione).</summary>
    static Control ReconnectButton(AppState st)
    {
        var b = Ui.Button("Riconnetti", () => st.ReconnectAll());
        b.FontSize = 11; b.Padding = new Thickness(8, 1); b.Margin = new Thickness(6, 0, 12, 0);
        ToolTip.SetTip(b, "Riapre subito i collegamenti con PSKReporter, RBN e i cluster (da soli si riprovano ogni 5 secondi)");
        return b;
    }

    void Tick()
    {
        var now = DateTime.UtcNow;
        var left = _st.NextRefresh - now;
        _clock.Text = L.F("{0:HH:mm:ss} UTC   ·   prossimo aggiornamento tra {1}", now, left.TotalSeconds > 0 ? $"{(int)left.TotalMinutes}:{left.Seconds:00}" : "—");
        if (now.Second == 0) _map.InvalidateVisual();     // greyline: un ridisegno al minuto
        if (now.Second % 10 == 0) _conn.Text = _st.ConnectionsText();   // l'ora dell'ultimo dato invecchia
        SyncHour();
        if (_activity.IsEffectivelyVisible && now.Second % 5 == 0) _activity.InvalidateVisual();
        _st.RequestCoverage();
        _st.RequestProp();   // anche a mappa aperta: il riquadro in alto a destra mostra la banda migliore di adesso
    }

    // ------------------------------------------------------------------ barra in alto

    Control BuildToolbar()
    {
        var bar = new WrapPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(new Image { Source = Ui.Icon(), Width = 30, Height = 30, Margin = new Thickness(0, 0, 4, 0) });
        bar.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { Ui.Label("YA-PROP", 16, true, Ui.Th.BandFg), Ui.Label(_st.MyCall + "  " + _st.MyLoc, 11, false, Ui.Th.BandFg) }
        });
        bar.Children.Add(new Border { Width = 14 });

        TextBlock L(string t) { var l = Ui.Label(t, 12, false, Ui.Th.BandFg); l.Margin = new Thickness(8, 0, 3, 0); return l; }
        bar.Children.Add(L("Aggiornamento"));
        bar.Children.Add(Ui.Combo(AppState.RefreshChoices.Select(m => m + " min"), Array.IndexOf(AppState.RefreshChoices, _st.RefreshMin), i => _st.SetRefresh(AppState.RefreshChoices[i]), 90));
        bar.Children.Add(L("Banda"));
        var bands = new[] { "Tutte" }.Concat(Bands.SpotFilter).ToList();
        bar.Children.Add(_bandCombo = Ui.Combo(bands, Math.Max(0, bands.IndexOf(_st.BandFilter)), i => { _st.BandFilter = i == 0 ? "" : bands[i]; _st.SaveSettings(); _st.Rebuild(); }, 90));
        bar.Children.Add(Ui.Button("Aggiorna ora", () => _st.RefreshNow(true), true));
        bar.Children.Add(Ui.Button("Vista intera", () => _map.ResetView()));
        bar.Children.Add(Ui.Button("Impostazioni", () => new SettingsWindow(_st, () => _map.InvalidateVisual()).ShowDialog(this)));
        bar.Children.Add(Ui.Button("About", () => new AboutWindow().ShowDialog(this)));
        // grandezza dell'interfaccia 80-150%, come in YA-NEC
        var gl = L(L_F("Grandezza {0} %", _st.UiScale));
        gl.Margin = new Thickness(14, 0, 3, 0);
        var gs = new Slider { Minimum = 80, Maximum = 150, Value = _st.UiScale, Width = 120, SmallChange = 10, LargeChange = 10,
                              TickFrequency = 10, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, -6, 0, -6) };
        ToolTip.SetTip(gs, "Grandezza dell'interfaccia e delle scritte sulla mappa, dall'80 al 150 %. Si salva in YA-PROP.ini.");
        gs.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            int v = (int)(Math.Round(gs.Value / 10) * 10);
            if (v == _st.UiScale) return;
            _st.UiScale = v; _st.SaveSettings();
            gl.Text = L_F("Grandezza {0} %", v);
            if (_scale != null) _scale.LayoutTransform = new ScaleTransform(_st.UiFactor, _st.UiFactor);
        };
        bar.Children.Add(gl);
        bar.Children.Add(gs);
        return new Border { Background = Ui.B(Ui.Th.Band), Padding = new Thickness(8, 5), Child = bar };
    }

    // ------------------------------------------------------------------ livelli e fonti

    ComboBox _kind; CheckBox _cover;

    async void IotaDialog() { await new IotaWindow(_st).ShowDialog(this); _map.InvalidateVisual(); }

    void SelectKind() => _kind.SelectedIndex = Array.IndexOf(YaProp.Core.Prop.CoverageKind.All, _st.CoverageKindSel);

    PropControl _atlas; ComboBox _bandCombo;

    /// <summary>La mia stazione per "Dove arrivo io": antenna, altezza, potenza e modo, gli stessi della linguetta Propagazione.</summary>
    Control StationBox()
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var pr = _st.Prop;
        double Num(string t, double def) => double.TryParse((t ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out var v) ? v : def;
        TextBox Box(Func<double> get, Action<double> set)
        {
            var b = new TextBox { Text = get().ToString("0.#", ci), Width = 50, FontSize = 12, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            void Commit() { double v = Num(b.Text, get()); if (v != get()) { set(v); _st.StationEdited(); } b.Text = get().ToString("0.#", ci); }
            b.LostFocus += (_, _) => Commit();
            b.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Commit(); };
            return b;
        }
        TextBlock Lb(string t) { var l = Ui.Label(t, 11, false, Ui.Th.Muted); l.VerticalAlignment = VerticalAlignment.Center; l.Margin = new Thickness(0, 0, 2, 0); return l; }
        var ant = Ui.Combo(YaProp.Core.Prop.AntModels.Names, pr.AntModel, i => { if (i == pr.AntModel) return; pr.AntModel = i; _st.StationEdited(); }, 158);
        var mode = Ui.Combo(PropSettings.Modes, pr.Mode, i => { if (i == pr.Mode) return; pr.Mode = i; pr.ReqSnr = PropSettings.ModeSnr[i]; _st.StationEdited(); }, 72);
        var h = Box(() => pr.AntHeight, v => pr.AntHeight = Math.Max(0, Math.Min(300, v)));
        var w = Box(() => pr.PowerW, v => pr.PowerW = Math.Max(0.1, v));
        ToolTip.SetTip(ant, "La mia antenna. File, antenne di VOACAP, antenne per banda, suolo, direzione e terreno si scelgono nella linguetta Propagazione.");
        var per = Ui.Label("Ci sono antenne diverse per banda: per quelle bande antenna e altezza si cambiano nella linguetta Propagazione, «Per banda…».", 11, false, 0xFFB45309);
        per.IsVisible = pr.PerBand;
        _st.StationChanged += () => Dispatcher.UIThread.Post(() =>
        {
            per.IsVisible = pr.PerBand;
            ant.SelectedIndex = pr.AntModel; mode.SelectedIndex = pr.Mode;
            h.Text = pr.AntHeight.ToString("0.#", ci); w.Text = pr.PowerW.ToString("0.#", ci);
        });
        return new Border
        {
            BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 3), Margin = new Thickness(0, 4),
            Child = new StackPanel
            {
                Children =
                {
                    Ui.Label("La mia stazione", 11, true),
                    new StackPanel { Orientation = Orientation.Horizontal, Children = { Lb("Antenna"), ant } },
                    new StackPanel { Orientation = Orientation.Horizontal, Children = { Lb("altezza (m)"), h, Lb("Modo"), mode } },
                    new StackPanel { Orientation = Orientation.Horizontal, Children = { Lb("Potenza (W)"), w } },
                    per,
                }
            }
        };
    }

    TextBlock _hourText; Slider _hour; Button _play; bool _hourSync;

    /// <summary>Cursore dell'ora, scritta e pulsante secondo lo stato (l'animazione li muove da sola).</summary>
    void SyncHour()
    {
        if (_hour == null) return;
        _hourSync = true;
        _hour.Value = _st.CoverageHourNow;
        _hourSync = false;
        _hourText.Text = _st.CoverageHourNow.ToString("00") + " UTC";
        _play.Content = _st.CoveragePlay ? L.T("Ferma") : L.T("Anima 24 ore") + (_st.CoverageBusy && _st.CoverageReady > 1 ? " " + _st.CoverageReady + "/24" : "");
    }

    Control BuildLayers()
    {
        var p = new StackPanel { Spacing = 2 };
        void Redraw() { _st.SaveSettings(); _map.InvalidateVisual(); }
        void Rebuild() { _st.SaveSettings(); _st.Rebuild(); }

        // prima la propagazione, poi (sotto) le decodifiche e i log: qui non ci sono i livelli "Chi mi sente" e "Chi sento io" di YA-GT
        p.Children.Add(Ui.Section("Mappa"));
        p.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                Ui.Label("Proiezione", 12),
                Ui.Combo(new[] { "Mercatore", "Azimutale" }, _st.Proj == ProjKind.Azimuthal ? 1 : 0, i => { _st.Proj = i == 1 ? ProjKind.Azimuthal : ProjKind.Mercator; Redraw(); }, 130),
            }
        });
        p.Children.Add(Ui.Check("Quadrati WWL (locatori)", _st.LayerGrid, v => { _st.LayerGrid = v; Redraw(); }, "Griglia Maidenhead: campi, e quadrati quando si ingrandisce"));
        p.Children.Add(Ui.Check("Paesi DXCC", _st.LayerDxcc, v => { _st.LayerDxcc = v; Redraw(); }, "Prefisso di ogni paese DXCC, da cty.dat; ingrandendo compare anche il nome"));
        p.Children.Add(Ui.Check("Call area", _st.LayerAreas, v => { _st.LayerAreas = v; Redraw(); }, "Le call area dei paesi in cui la cifra dice la zona (W6, JA8, I8…): si vedono ingrandendo la mappa"));
        p.Children.Add(Ui.Check("Isole IOTA", _st.LayerIota, v => { _st.LayerIota = v; Redraw(); if (v && _st.Iota.Groups.Count == 0) IotaDialog(); }, "Riferimento di ogni gruppo IOTA ingrandendo la mappa; nella riga in basso, i gruppi che possono comprendere il punto sotto il mouse"));
        p.Children.Add(Indent(Ui.Button("Elenco IOTA…", IotaDialog)));

        p.Children.Add(Ui.Section("Livelli della mappa"));
        p.Children.Add(_cover = Ui.Check("Mappa della previsione", _st.LayerCoverage, v => { _st.LayerCoverage = v; if (!v) _st.SetCoveragePlay(false); _st.SaveSettings(); _st.RequestCoverage(); _map.InvalidateVisual(); },
            "«Qualità della propagazione»: che cosa passa sulla banda scelta in alto con 100 W e un'antenna isotropa. «Dove arrivo io»: fin dove basta la mia stazione, con antenna, altezza, potenza e modo scritti qui sotto. Senza una banda scelta si vedono i 20 m; con i 6 m, la probabilità dello strato Es."));
        p.Children.Add(Indent(_kind = Ui.Combo(YaProp.Core.Prop.CoverageKind.Names, Array.IndexOf(YaProp.Core.Prop.CoverageKind.All, _st.CoverageKindSel), i => { _st.CoverageKindSel = YaProp.Core.Prop.CoverageKind.All[i]; _st.SaveSettings(); _st.RequestCoverage(); }, 215)));
        p.Children.Add(StationBox());
        // ora: cursore, animazione, ritorno all'adesso
        _hourText = Ui.Label("", 12, true); _hourText.Width = 62;
        _hour = new Slider { Minimum = 0, Maximum = 23, Width = 128, TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(2, -6, 2, -6), Value = _st.CoverageHourNow };
        ToolTip.SetTip(_hour, "Ora UTC della mappa: la previsione vale per ogni ora del giorno. Con un'altra ora la greyline la segue e i dati in diretta si nascondono.");
        _hour.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty && !_hourSync) { _st.SetCoveragePlay(false); _st.SetCoverageHour((int)Math.Round(_hour.Value)); } };
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { _hourText, _hour } }));
        _play = Ui.Button("Anima 24 ore", () => { _st.SetCoveragePlay(!_st.CoveragePlay); SyncHour(); });
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { _play, Ui.Button("Adesso", () => { _st.SetCoveragePlay(false); _st.SetCoverageHour(-1); SyncHour(); }) } }));
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Opacità", 11, false, Ui.Th.Muted), Slider(_st.CoverageAlpha, v => { _st.CoverageAlpha = v; Redraw(); }) } }));
        p.Children.Add(Ui.Check("Ionosonde GIRO (foEs, foF2)", _st.LayerGiro, v => { _st.LayerGiro = v; Redraw(); }, "Stazioni della rete GIRO (lgdc.uml.edu), aggiornate ogni 15 minuti: triangolo del colore della foEs, con foF2 e MUF(3000) nel suggerimento. Correggono la foEs prevista e, se manca KC2G, danno l'SSN effettivo."));
        p.Children.Add(Ui.Check("Propagazione KC2G", _st.LayerKc2g, v => { _st.LayerKc2g = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.InvalidateVisual(); }, "prop.kc2g.com: curve della MUF(3000) o della foF2 e valori delle ionosonde"));
        p.Children.Add(Indent(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                Ui.Combo(new[] { "MUF(3000)", "foF2" }, _st.Kc2gMetric == "fof2" ? 1 : 0, i => { _st.Kc2gMetric = i == 1 ? "fof2" : "mufd"; _st.SaveSettings(); if (_st.LayerKc2g) _st.RefreshNow(); }, 125),
                Slider(_st.Kc2gAlpha, v => { _st.Kc2gAlpha = v; Redraw(); }),
            }
        }));
        p.Children.Add(Ui.Check("Greyline (giorno/notte)", _st.LayerGreyline, v => { _st.LayerGreyline = v; Redraw(); }));
        p.Children.Add(Ui.Check("Aurora NOAA (OVATION)", _st.LayerAurora, v => { _st.LayerAurora = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.InvalidateVisual(); }, "Probabilità di aurora del NOAA SWPC, ridisegnata in Mercatore e in azimutale"));
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Opacità", 11, false, Ui.Th.Muted), Slider(_st.AuroraAlpha, v => { _st.AuroraAlpha = v; Redraw(); }) } }));
        p.Children.Add(Ui.Check("Clic sulla mappa: destinazione, traiettoria SP e LP", _st.ClickPaths, v => { _st.ClickPaths = v; Redraw(); }));
        p.Children.Add(Ui.Check("Indici e destinazione (in alto a destra)", _st.LayerStats, v => { _st.LayerStats = v; Redraw(); }));

        p.Children.Add(Ui.Check("Le mie decodifiche (UDP)", _st.LayerDecodes, v =>
        {
            _st.LayerDecodes = v;
            if (v && !_st.UdpEnabled && _udpBox != null) _udpBox.IsChecked = true;   // di serie l'ascolto UDP è spento: il livello lo accende
            Rebuild();
        }, "Decodifiche di WSJT-X/JTDX/MSHV ricevute via UDP: nuvoletta ovale"));
        _udpBox = Ui.Check("Ascolto UDP (WSJT-X, JTDX, MSHV)", _st.UdpEnabled, v => { _st.UdpEnabled = v; _st.ApplySources(); Rebuild(); }, "Porta e inoltro UDP in Impostazioni");
        p.Children.Add(Indent(_udpBox));
        var age = Ui.Combo(AppState.AgeChoices.Select(m => m < 60 ? m + " min" : m / 60 + " h"), Array.IndexOf(AppState.AgeChoices, _st.AgeMin), i => { _st.AgeMin = AppState.AgeChoices[i]; Rebuild(); }, 85);
        ToolTip.SetTip(age, "Per quanto tempo le decodifiche restano sulla mappa");
        p.Children.Add(Indent(age));
        p.Children.Add(Indent(Ui.Check("Nominativo nei fumetti", _st.BubbleCalls, v => { _st.BubbleCalls = v; Redraw(); })));
        p.Children.Add(Indent(Ui.Check("Percorsi (cerchio massimo)", _st.LayerPaths, v => { _st.LayerPaths = v; Redraw(); })));

        p.Children.Add(Ui.Check("Quadrati (LoTW + log)", _st.LayerLotw, v => { _st.LayerLotw = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _st.Rebuild(); }, "Arancio = lavorato, verde = LoTW, blu = QSL, grigio = confermato su tutte le bande 80-10 m (esclusi i 60 m)"));
        _lotwTag = new ComboBox { FontSize = 12, Width = 190, Margin = new Thickness(2) };
        FillLotwTags();
        _lotwTag.SelectionChanged += (_, _) => { if (_lotwTag.SelectedItem is ComboBoxItem it && it.Tag is string tag) { _st.LotwTag = tag; Rebuild(); } };
        p.Children.Add(Indent(_lotwTag));
        p.Children.Add(Indent(Ui.Check("Solo confermati", _st.LotwOnlyConfirmed, v => { _st.LotwOnlyConfirmed = v; Rebuild(); })));
        p.Children.Add(Indent(new WrapPanel
        {
            Children =
            {
                Ui.Button("Scarica da LoTW…", async () => { await new LotwWindow(_st).ShowDialog(this); FillLotwTags(); _st.Rebuild(); }),
                Ui.Button("Apri ADIF…", async () => await OpenAdif()),
            }
        }));

        p.Children.Add(Ui.Check("QSO dei log (QLog e altri)", _st.LayerQLog, v => { _st.LayerQLog = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.InvalidateVisual(); }, "Legge qlog.db e gli altri log scelti nelle Impostazioni (copie in sola lettura): quadratini verdi = LoTW, blu = QSL, arancio = lavorato"));
        p.Children.Add(Indent(Ui.Label((string.IsNullOrEmpty(_st.QLogPath) ? "qlog.db: posizione standard di QLog" : _st.QLogPath) + (StationLogs.Lines(_st.LogSources).Any() ? $" · altri log: {StationLogs.Lines(_st.LogSources).Count()}" : ""), 10, false, Ui.Th.Muted)));

        // gli spot sono solo un dato per la correzione: di serie basta PSKReporter
        var sec = Ui.Section("Spot: correzione e attività FT8");
        ToolTip.SetTip(sec, "Gli spot non si vedono sulla mappa: servono a confrontare la previsione con chi ti ha sentito e chi hai sentito nell'ultima ora, e a contare l'attività FT8 dei dintorni.");
        p.Children.Add(sec);
        p.Children.Add(Ui.Check("Attività FT8 delle stazioni vicine", _st.ActivityOn, v => _st.SetActivity(v, _st.ActivityKm), "Conta gli spot FT8 fra le stazioni vicine e il resto del mondo, nella linguetta «Attività FT8». Sulla mappa non si disegna niente. Con PSKReporter usa più traffico di rete, tanto più quanto è grande il raggio."));
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Raggio", 11, false, Ui.Th.Muted), Ui.Combo(AppState.ActivityKmChoices.Select(k => k + " km"), Array.IndexOf(AppState.ActivityKmChoices, _st.ActivityKm), i => _st.SetActivity(_st.ActivityOn, AppState.ActivityKmChoices[i]), 95) } }));
        p.Children.Add(Ui.Check("PSKReporter (MQTT)", _st.SrcPsk, v => { _st.SrcPsk = v; _st.SaveSettings(); _st.ApplySources(); }, "mqtt.pskreporter.info, più lo storico dell'ultima ora via HTTP"));
        p.Children.Add(Ui.Check("Reverse Beacon Network", _st.SrcRbn, v => { _st.SrcRbn = v; _st.SaveSettings(); _st.ApplySources(); }, "telnet.reversebeacon.net porte 7000 (CW/RTTY) e 7001 (FT8/FT4)"));
        p.Children.Add(Ui.Check("DM4X (cluster telnet)", _st.SrcDm4x, v => { _st.SrcDm4x = v; _st.SaveSettings(); _st.ApplySources(); }, "Cluster di spot PSKReporter, con i locatori dei due capi. Un cluster accetta un solo collegamento per nominativo: se è aperto anche YA-GT, lascialo spento."));
        p.Children.Add(Ui.Check("Cluster DX, a scelta:", _st.SrcCl2, v => { _st.SrcCl2 = v; _st.SaveSettings(); _st.ApplySources(); }, "I 58 nodi ricontrollati per YA-CONTEST, DXMAPS e due indirizzi miei. Un nodo alla volta: gli spot servono alla correzione e all'attività FT8."));
        var cl = new ComboBox { FontSize = 12, Width = 225, Margin = new Thickness(2) };
        void FillClusters()
        {
            var nodes = _st.ClusterNodes();
            cl.Items.Clear();
            foreach (var n in nodes)
            {
                var it = new ComboBoxItem { Content = n.Title, Tag = n.Id };
                ToolTip.SetTip(it, (n.Address + "  " + n.Software + (n.Note != "" ? "\n" + n.Note : "")).Trim());
                cl.Items.Add(it);
            }
            cl.SelectedIndex = Math.Max(0, nodes.FindIndex(n => n.Id == _st.Cluster.Id));
        }
        FillClusters();
        cl.SelectionChanged += (_, _) => { if (cl.SelectedItem is ComboBoxItem { Tag: string id } && id != _st.ClusterId) _st.SetCluster(id); };
        p.Children.Add(Indent(cl));
        p.Children.Add(Indent(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children =
            {
                Ui.Check("Rete skimmer", _st.Cl2Skimmer, v => _st.SetSkimmer(v), "Accende o spegne gli spot automatici del cluster scelto, con i comandi del suo programma (DX Spider, CC Cluster, AR-Cluster)"),
                Ui.Button("Indirizzi miei…", async () => { await new OwnClusterWindow(_st).ShowDialog(this); FillClusters(); }),
            }
        }));

        p.Children.Add(Ui.Section("Tema"));
        p.Children.Add(Ui.Combo(new[] { "Chiaro (YA-NEC)", "Notte" }, _st.ThemeKey == "notte" ? 1 : 0, i => { _st.ThemeKey = i == 1 ? "notte" : "chiaro"; _map.MapTheme = YaProp.Core.Theme.Get(_st.ThemeKey); _propView?.SetTheme(_map.MapTheme); _activity.Th = _map.MapTheme; _atlas.Th = _map.MapTheme; _atlas.InvalidateVisual(); _activity.InvalidateVisual(); Redraw(); }, 170));
        return p;
    }

    static Control Indent(Control c) { c.Margin = new Thickness(22, 0, 0, 2); return c; }

    static Slider Slider(int value, Action<int> changed)
    {
        var s = new Slider { Minimum = 10, Maximum = 100, Value = value, Width = 90, Margin = new Thickness(6, -6, 0, -6) };
        ToolTip.SetTip(s, "Opacità");
        s.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) changed((int)s.Value); };
        return s;
    }

    void FillLotwTags()
    {
        var keep = _st.LotwTag;
        _lotwTag.Items.Clear();
        void Add(string tag, string title) { _lotwTag.Items.Add(new ComboBoxItem { Content = L.T(title), Tag = tag }); }
        Add("BAND", "Banda scelta in alto"); Add("ALL", "Tutte le bande"); Add("G:1", "HF 80-10 m"); 
        foreach (var b in _st.Lotw.BandsPresent(_st.LogQsos()).Where(Bands.InScope)) Add("B:" + b, b);
        var idx = _lotwTag.Items.Cast<ComboBoxItem>().ToList().FindIndex(i => (string)i.Tag == keep);
        _lotwTag.SelectedIndex = idx >= 0 ? idx : 0;
    }

    async Task OpenAdif()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("Apri file ADIF del log"), AllowMultiple = true,
            FileTypeFilter = new[] { new FilePickerFileType("ADIF") { Patterns = new[] { "*.adi", "*.adif", "*.ADI" } }, FilePickerFileTypes.All },
        });
        foreach (var f in files)
        {
            var path = f.TryGetLocalPath();
            if (path == null) continue;
            try { _st.Lotw.Merge(File.ReadAllBytes(path), false, Path.GetFileName(path)); } catch (Exception ex) { _status.Text = "ADIF: " + ex.Message; }
        }
        FillLotwTags();
        _st.Rebuild();
    }

    // ------------------------------------------------------------------ prova automatica (GitHub): giro dei livelli con fotografie

    void StartTour()
    {
        var env = Environment.GetEnvironmentVariable("YAPROP_TOUR");
        if (string.IsNullOrEmpty(env) || !int.TryParse(env, out var sec) || sec <= 0) return;
        int step = 0;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
        t.Tick += (_, _) =>
        {
            step++;
            switch (step)
            {
                case 1: _st.LayerAurora = true; _st.RefreshNow(); break;
                case 2: _st.Proj = ProjKind.Azimuthal; break;
                // le decodifiche e i quadrati di esempio
                case 3: _st.Proj = ProjKind.Mercator; _st.LayerAurora = false; _st.LayerCoverage = false; _st.UdpEnabled = true; _st.LayerDecodes = true; _st.LayerLotw = true; _st.Rebuild(); break;
                // linguetta Propagazione verso il Nord America, Yagi 3 elementi, poi la finestra delle antenne per banda
                case 4: _st.Prop.AntModel = YaProp.Core.Prop.AntModels.Yagi2 + 1; _st.Prop.AntHeight = 15; _st.StationEdited(); _st.SetDestText("FN31", out _); _tabs.SelectedIndex = 1; break;
                case 5: _tourWin = _propView.TourBandDialog(); break;
                // mappa con la copertura VOACAP dei 20 m e la destinazione
                case 6: try { _tourWin?.Close(); } catch { } _tabs.SelectedIndex = 0; _st.LayerLotw = false; _st.LayerDecodes = false; _st.UdpEnabled = false; _st.BandFilter = "20m"; _st.LayerCoverage = true; _st.Rebuild(); _st.RequestCoverage(); break;
                // mappe per banda e attività FT8
                case 7: _tabs.SelectedIndex = 3; break;
                case 8: _tabs.SelectedIndex = 2; break;
                default: t.Stop(); break;
            }
            _map.InvalidateVisual();
        };
        t.Start();
    }
}
