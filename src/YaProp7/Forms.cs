using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace YaProp.Core.Win7;

/// <summary>La mappa in WinForms (stesso disegno della versione Avalonia).</summary>
public sealed class MapPanel : Control
{
    public readonly MapRenderer Renderer = new MapRenderer();
    public AppState State;
    public Theme Theme = Theme.Get("chiaro");
    public event Action<string> HoverChanged;
    readonly ToolTip _tip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 15000 };
    Point _last;
    bool _drag;
    string _hover = "";

    /// <summary>Esito della richiesta di chiamata (doppio clic su una mia decodifica), da mostrare nella barra in basso.</summary>
    public event Action<string> CallRequested;
    readonly Timer _blink = new Timer { Interval = 500 };

    public MapPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Cross;   // si sceglie un punto
        // le nuvolette dei quadrati nuovi lampeggiano: si ridisegna ogni mezzo secondo solo se ce n'è qualcuno
        _blink.Tick += (_, _) => { if (Renderer.Blinking) Invalidate(); };
        _blink.Start();
    }

    HitArea CallHit(double x, double y)
    {
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Call != "" && Renderer.Hits[i].Contains(x, y)) return Renderer.Hits[i];
        return null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (State == null) return;
        try { Renderer.Render(new GdiCanvas(e.Graphics), State, Theme, ClientSize.Width, ClientSize.Height); }
        catch (Exception ex) { ErrorLog.Write("disegno della mappa", ex); }
    }

    public void ResetView()
    {
        Renderer.Proj.Width = ClientSize.Width; Renderer.Proj.Height = ClientSize.Height;
        Renderer.Proj.Fit();
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        var p = Renderer.Proj;
        bool first = p.Width < 10 || p.Width == 800 && p.Height == 600;
        p.Width = ClientSize.Width; p.Height = ClientSize.Height;
        if (first && ClientSize.Width > 10) p.Fit(); else p.Clamp();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Renderer.Proj.ZoomAt(e.X, e.Y, e.Delta > 0 ? 1.25 : 0.8);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var h = State != null ? CallHit(e.X, e.Y) : null;
        if (h != null) CallRequested?.Invoke(State.RequestCall(h.Call, h.Grid));
        else { if (_clicked) State?.UndoDest(); ResetView(); }   // vista intera, con la destinazione di prima del doppio clic
        _clicked = false;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Clicks > 1) return;   // secondo clic di un doppio clic: non deve scegliere un'altra destinazione
        if (e.Button == MouseButtons.Left) { _drag = true; _last = e.Location; _down = e.Location; Capture = true; }
    }

    Point _down;
    /// <summary>L'ultimo clic ha cambiato la destinazione (serve al doppio clic, che la rimette com'era).</summary>
    bool _clicked;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_drag && e.Button == MouseButtons.Left && Math.Abs(e.X - _down.X) < 4 && Math.Abs(e.Y - _down.Y) < 4 && State != null)
        {
            // clic senza trascinare: sceglie (o toglie) la destinazione della previsione
            _clicked = Renderer.Click(State, e.X, e.Y);
            Invalidate();
        }
        _drag = false; Capture = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag)
        {
            Renderer.Proj.Pan(e.X - _last.X, e.Y - _last.Y);
            _last = e.Location;
            Invalidate();
            return;
        }
        string text = ""; bool hit = false;
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Contains(e.X, e.Y)) { text = Renderer.Hits[i].Text; hit = true; break; }
        if (!hit && State != null) text = Renderer.PointText(State, e.X, e.Y);
        if (text != _hover)
        {
            _hover = text;
            if (hit) _tip.SetToolTip(this, text); else _tip.SetToolTip(this, null);
            HoverChanged?.Invoke(text);
        }
    }
}

/// <summary>Finestra di avvio: nominativo e locatore a 6 caratteri.</summary>
public sealed class StartForm : Form
{
    readonly AppState _st;
    readonly TextBox _call, _loc;
    readonly Label _err;

    public StartForm(AppState st)
    {
        _st = st;
        Text = "YA-PROP — avvio";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(460, 290);
        BackColor = W.C(W.Th.Page);
        Font = W.Ui;

        var head = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = W.C(W.Th.Band) };
        head.Controls.Add(new PictureBox { Image = W.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(12, 10, 44, 44) });
        var title = new Label { Text = "YA-PROP", Font = W.MakeFont(15, FontStyle.Bold), ForeColor = W.C(W.Th.BandFg), AutoSize = true, Location = new Point(64, 8) };
        var sub = new Label { Text = "Propagazione HF: previsione VOACAP, MUF, greyline e aurora su una mappa a livelli", Font = W.Ui, ForeColor = W.C(W.Th.BandFg), Location = new Point(66, 34), AutoSize = true, MaximumSize = new Size(380, 0) };
        head.Controls.Add(title); head.Controls.Add(sub);
        Controls.Add(head);

        Controls.Add(new Label { Text = "Nominativo", AutoSize = true, Location = new Point(18, 88) });
        _call = new TextBox { Text = st.MyCall != "" ? st.MyCall : "IC8TEM", Font = W.MakeFont(12), Location = new Point(190, 84), Width = 200, CharacterCasing = CharacterCasing.Upper, MaxLength = 16 };
        Controls.Add(_call);
        Controls.Add(new Label { Text = "Locatore (6 caratteri)", AutoSize = true, Location = new Point(18, 128) });
        _loc = new TextBox { Text = Locator.IsValid6(st.MyLoc) ? st.MyLoc : "JN70cn", Font = W.MakeFont(12), Location = new Point(190, 124), Width = 120, MaxLength = 6 };
        Controls.Add(_loc);
        Controls.Add(new Label { Text = "Il locatore è il punto di partenza delle previsioni e il centro della mappa azimutale.", ForeColor = W.C(W.Th.Muted), Location = new Point(18, 162), Size = new Size(420, 34) });
        // avviso voluto da IC8TEM (23/12/2026)
        var prob = new Label { Text = "Il calcolo è evidentemente probabilistico e non legato agli effetti del meteo locale che possono inficiare la realtà percepita all'antenna.", ForeColor = W.C(W.Th.Text), Location = new Point(18, 198), AutoSize = true, MaximumSize = new Size(424, 0) };
        Controls.Add(prob);
        _err = new Label { ForeColor = Color.Firebrick, Location = new Point(18, 198), Size = new Size(420, 20) };
        Controls.Add(_err);
        var ok = new Button { Text = "Avvia", Location = new Point(352, 240), Size = new Size(90, 30), BackColor = W.C(W.Th.Accent), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Text = "Esci", Location = new Point(254, 240), Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
        Controls.Add(ok); Controls.Add(cancel);
        AcceptButton = ok; CancelButton = cancel;
        W.Translate(this);
        // l'avviso va a capo secondo la lingua: quello che sta sotto scende
        int down = prob.GetPreferredSize(new Size(424, 0)).Height + 8;
        _err.Top += down; ok.Top += down; cancel.Top += down; ClientSize = new Size(ClientSize.Width, ClientSize.Height + down);
        // il sottotitolo va a capo: secondo la lingua e la grandezza delle scritte la fascia si allunga e il resto scende
        sub.Top = Math.Max(34, title.Top + title.PreferredHeight);
        int more = Math.Max(0, sub.Top + sub.GetPreferredSize(new Size(380, 0)).Height + 6 - head.Height);
        if (more > 0)
        {
            head.Height += more;
            foreach (Control c in Controls) if (c != head) c.Top += more;
            ClientSize = new Size(ClientSize.Width, ClientSize.Height + more);
        }
    }

    void Accept()
    {
        var call = _call.Text.Trim().ToUpperInvariant();
        var loc = _loc.Text.Trim();
        if (call.Length < 3 || !call.Any(char.IsDigit) || !call.Any(char.IsLetter) || call.Any(ch => !char.IsLetterOrDigit(ch) && ch != '/'))
        { _err.Text = L.T("Nominativo non valido."); return; }
        if (!Locator.IsValid6(loc)) { _err.Text = L.T("Il locatore deve avere 6 caratteri, es. JN70cn."); return; }
        _st.SetStation(call, loc);
        DialogResult = DialogResult.OK;
        Close();
    }
}

/// <summary>Finestra principale della versione Windows 7.</summary>
public sealed class MainForm : Form
{
    readonly AppState _st;
    readonly MapPanel _map;
    readonly Label _status, _conn, _hover, _clock;
    TabControl _tabs;
    Form _tourWin;
    readonly Timer _tick;
    readonly ToolTip _tips = new ToolTip();
    ComboBox _lotwTag;
    CheckBox _udpBox, _rbnBox;
    PropPage _prop;
    FlowLayoutPanel _left;
    Splitter _split;
    List<string> _lotwTags = new List<string>();

    public MainForm(AppState st)
    {
        _st = st;
        Text = $"YA-PROP {AppState.FullVersion} (Windows 7) — {st.MyCall} {st.MyLoc}";
        Icon = W.AppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1340, 740);
        MinimumSize = new Size(900, 560);
        BackColor = W.C(W.Th.Page);
        Font = W.Ui;
        if (Environment.GetEnvironmentVariable("YAPROP_MAXIMIZED") == "1") WindowState = FormWindowState.Maximized;

        _map = new MapPanel { State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill };
        _status = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 18, ForeColor = W.C(W.Th.Muted) };
        _conn = new Label { AutoSize = false, Dock = DockStyle.Fill, Height = 18 };
        _clock = new Label { AutoSize = true, Dock = DockStyle.Right, Font = W.UiBold };
        _hover = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 18, UseMnemonic = false, AutoEllipsis = true };   // i nomi IOTA possono avere "&" ed essere lunghi
        _map.HoverChanged += t => _hover.Text = t;
        _map.CallRequested += t => { _hover.Text = t; try { _tips.Show(t, _map, 20, 20, 4000); } catch { } };

        // la riga del mouse (locatore, coordinate, distanza) sta in cima alla barra, con margine sotto: non finisce sotto il bordo
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 76, BackColor = W.C(W.Th.Bar), Padding = new Padding(8, 3, 8, 10) };
        var row1 = new Panel { Dock = DockStyle.Top, Height = 24 };
        var reconnect = W.Button("Riconnetti", () => st.ReconnectAll());
        reconnect.Dock = DockStyle.Right; reconnect.AutoSize = false; reconnect.Height = 24; reconnect.Padding = new Padding(0); reconnect.Width = (int)(90 * W.Factor); reconnect.Margin = new Padding(0);
        reconnect.Font = W.MakeFont(7.5f, FontStyle.Regular);
        _tips.SetToolTip(reconnect, L.T("Riapre subito i collegamenti con PSKReporter, RBN e i cluster (da soli si riprovano ogni 5 secondi)"));
        row1.Controls.Add(_conn); row1.Controls.Add(reconnect); row1.Controls.Add(_clock);
        bottom.Controls.Add(_status); bottom.Controls.Add(row1); bottom.Controls.Add(_hover);

        var left = _left = new FlowLayoutPanel { Dock = DockStyle.Left, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = W.C(W.Th.Panel), Padding = new Padding(8, 4, 4, 8) };
        _prop = new PropPage(st, Theme.Get(st.ThemeKey)) { Dock = DockStyle.Fill };   // prima del fascione, che ne ospita le opzioni
        BuildLayers(left);
        // linguette «vive» delle Impostazioni: si costruiscono una volta e la finestra delle impostazioni le ospita quando è aperta
        _live = new (string, FlowLayoutPanel)[] { ("Stazione", StationOptions()), ("Previsione", CalcOptions()), ("Mappa", MapOptions()), ("Radio", RadioOptions()), ("Spot e cluster", SpotOptions()), ("Decodifiche e log", LogOptions()) };
        foreach (var (_, c) in _live) W.Translate(c);
        // fascione delle opzioni: si allarga e si stringe trascinando il bordo, e la larghezza si ricorda
        _split = new Splitter { Dock = DockStyle.Left, Width = 5, BackColor = W.C(W.Th.Line) };
        _tips.SetToolTip(_split, L.T("Trascina per allargare o stringere le opzioni; doppio clic: larghezza di serie"));
        _split.SplitterMoved += (_, _) =>
        {
            if (left.Width == LeftWidth()) return;   // un clic senza trascinare
            st.PanelWidth = Math.Max(PanelMin, Math.Min(PanelMax, (int)Math.Round(left.Width / W.Factor)));
            st.SaveSettings();
        };
        _split.DoubleClick += (_, _) => { st.PanelWidth = 0; st.SaveSettings(); FitLeft(); };

        // al centro le linguette: la mappa, la previsione verso la destinazione (sperimentale), l'attività FT8 e le mappe per banda
        _map.Dock = DockStyle.Fill;
        var tabs = _tabs = new TabControl { Dock = DockStyle.Fill, Font = W.Ui };
        var tMap = new TabPage("Mappa"); tMap.Controls.Add(_map);
        var tProp = new TabPage("Propagazione (sperimentale)"); tProp.Controls.Add(_prop);
        _activity = new PropPanel { State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill, Page = new ActivityRenderer() };
        var tAct = new TabPage("Attività FT8"); tAct.Controls.Add(_activity);
        _atlas = new PropPanel
        {
            State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill,
            Page = new YaProp.Core.Prop.AtlasRenderer { OpenBand = b => { _cover.Checked = true; _st.CoverageKindSel = _st.AtlasKind; SelectKind(); _bandCombo.SelectedItem = b; _tabs.SelectedIndex = 0; _st.RequestCoverage(); } }
        };
        var tAtl = new TabPage("Mappe per banda"); tAtl.Controls.Add(_atlas);
        _activityCw = new PropPanel { State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill, Page = new ActivityRenderer { Cw = true } };
        var tCw = new TabPage("Attività CW"); tCw.Controls.Add(_activityCw);
        _heard = new PropPanel { State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill, Page = new HeardRenderer { Chosen = () => _tabs.SelectedIndex = 1 } };
        var tHeard = new TabPage("Chi mi sente"); tHeard.Controls.Add(_heard);
        tabs.TabPages.Add(tMap); tabs.TabPages.Add(tProp); tabs.TabPages.Add(tAct); tabs.TabPages.Add(tCw); tabs.TabPages.Add(tHeard); tabs.TabPages.Add(tAtl);
        tabs.SelectedIndexChanged += (_, _) => { _prop.Active = tabs.SelectedIndex == 1; st.SetAtlas(tabs.SelectedIndex == 5); if (_prop.Active) st.RequestProp(); };
        // l'ultimo aggiunto si aggancia per primo: barra in basso, barra in alto, opzioni, bordo da trascinare, e le linguette nel resto
        Controls.Add(tabs);
        Controls.Add(_split);
        Controls.Add(left);
        Controls.Add(BuildToolbar());
        Controls.Add(bottom);
        W.Translate(this);
        FitLeft();   // dopo la traduzione: conta la lunghezza dei testi
        ClientSizeChanged += (_, _) => FitLeft();

        st.Updated += () => { try { BeginInvoke((Action)(() => { _map.Invalidate(); SyncHour(); SyncBand(); foreach (var pg in new[] { _activity, _activityCw, _heard }) if (pg.Visible) pg.Invalidate(); if (_atlas.Visible) _atlas.Invalidate(); _status.Text = st.StatusText(); })); } catch { } };
        st.ConnectionsChanged += () => { try { BeginInvoke((Action)(() => _conn.Text = st.ConnectionsText())); } catch { } };
        _tick = new Timer { Interval = 1000 };
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        Shown += (_, _) =>
        {
            st.Start(); _conn.Text = st.ConnectionsText(); StartTour();
            if (!string.IsNullOrEmpty(st.UpdateMessage)) _hover.Text = "YA-PROP " + st.UpdateMessage;
        };
        st.UdpSwitched += () => { try { BeginInvoke((Action)(() => { if (_udpBox != null) _udpBox.Checked = st.UdpEnabled; })); } catch { } };
        st.TuneMessage += t => { try { BeginInvoke((Action)(() => { _hover.Text = t; try { _tips.Show(t, _map, 20, 20, 4000); } catch { } })); } catch { } };
        st.RbnSwitched += () => { try { BeginInvoke((Action)(() => { if (_rbnBox != null) _rbnBox.Checked = st.SrcRbn; })); } catch { } };
        st.UdpProblems += r => { try { BeginInvoke((Action)(() => { using (var f = new UdpCheckForm(st, r)) f.ShowDialog(Front); })); } catch { } };
        // Windows: setup della versione nuova scaricato e controllato con la firma: si chiede se installarlo subito
        // avviso del setup pronto: dal controllo automatico non ruba la tastiera e Invio vale "Più tardi";
        // dal pulsante "Controlla adesso" viene davanti (base comune IC8TEM, V2)
        Updater.SetupReady += (v, pkg, manual) =>
        {
            try
            {
                BeginInvoke((Action)(() =>
                {
                    var f = new UpdateAskForm(L.F("È pronta la versione {0} di YA-PROP (setup scaricato e controllato con la firma).\nChiudo YA-PROP e la installo adesso? Impostazioni e dati restano.", v), manual);
                    f.Install += () => { if (Updater.RunSetup(pkg)) Close(); };
                    if (manual) f.ShowDialog(Front); else f.Show(this);
                }));
            }
            catch { }
        };
        Updater.Ready += v => { try { BeginInvoke((Action)(() => MessageBox.Show(Front, L.F("È stata installata la versione {0} di YA-PROP.\nEntra in funzione al prossimo avvio del programma.", v), L.T("YA-PROP — aggiornamento"), MessageBoxButtons.OK, MessageBoxIcon.Information))); } catch { } };
    }

    // larghezza delle opzioni, nelle stesse unità della versione Avalonia (pixel prima della grandezza dell'interfaccia)
    const int PanelMin = 200, PanelMax = 700, PanelDefault = 295, TabsMin = 300;

    /// <summary>Larghezza in pixel delle opzioni: quella scelta, con la grandezza dell'interfaccia, lasciando sempre posto alla mappa.</summary>
    int LeftWidth()
    {
        double w = (_st.PanelWidth > 0 ? Math.Max(PanelMin, Math.Min(PanelMax, _st.PanelWidth)) : PanelDefault) * W.Factor;
        return (int)Math.Round(Math.Max(PanelMin * W.Factor, Math.Min(w, ClientSize.Width - _split.Width - TabsMin * W.Factor)));
    }

    /// <summary>Applica la larghezza e i limiti del trascinamento (il massimo si dà come spazio minimo da lasciare alle linguette).</summary>
    void FitLeft()
    {
        if (_left == null || _split == null || WindowState == FormWindowState.Minimized || ClientSize.Width <= 0) return;
        _split.MinSize = (int)(PanelMin * W.Factor);
        _split.MinExtra = (int)Math.Max(TabsMin * W.Factor, ClientSize.Width - _split.Width - PanelMax * W.Factor);
        int w = LeftWidth();
        if (_left.Width != w) _left.Width = w;
        // le caselle con il testo lungo vanno a capo: niente barra di scorrimento orizzontale
        int room = w - SystemInformation.VerticalScrollBarWidth - _left.Padding.Horizontal - 4;
        W.Fit(_left, room);
    }

    void Tick()
    {
        var now = DateTime.UtcNow;
        var left = _st.NextRefresh - now;
        _clock.Text = L.F("{0:HH:mm:ss} UTC  ·  {2:HH:mm} locali   ·   prossimo aggiornamento tra {1}", now, left.TotalSeconds > 0 ? $"{(int)left.TotalMinutes}:{left.Seconds:00}" : "—", now.ToLocalTime());
        if (now.Second == 0) _map.Invalidate();
        if (now.Second % 10 == 0) _conn.Text = _st.ConnectionsText();   // l'ora dell'ultimo dato invecchia
        SyncHour();
        if (now.Second % 5 == 0) foreach (var pg in new[] { _activity, _activityCw, _heard }) if (pg.Visible) pg.Invalidate();
        _st.RequestCoverage();
        _st.RequestProp();   // anche a mappa aperta: il riquadro in alto a destra mostra la banda migliore di adesso
    }

    /// <summary>Cambia la grandezza di tutte le scritte della finestra (si leggono prima tutte, poi si cambiano: niente doppio ingrandimento).</summary>
    void Rescale(double oldF, double newF)
    {
        var list = new List<(Control c, float size, FontStyle style)>();
        void Walk(Control c)
        {
            if (c.Font.FontFamily.Name == W.Family.Name) list.Add((c, c.Font.SizeInPoints, c.Font.Style));
            foreach (Control k in c.Controls) Walk(k);
        }
        Walk(this);
        // le linguette delle Impostazioni di solito sono staccate dalla finestra: si cambiano lo stesso, i caratteri restano per la prossima apertura
        if (_set != null) Walk(_set); else foreach (var (_, c) in _live) Walk(c);
        SuspendLayout();
        foreach (var (c, size, style) in list) c.Font = new Font(W.Family, (float)Math.Max(5, size * newF / oldF), style);
        FitLeft();
        ResumeLayout(true);
        _set?.FitPages();
        _map.Invalidate();
        _prop?.Invalidate(true);
        _activity?.Invalidate(); _activityCw?.Invalidate(); _heard?.Invalidate(); _atlas?.Invalidate();
    }

    Control BuildToolbar()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = W.C(W.Th.Band), Padding = new Padding(6, 4, 6, 2), WrapContents = true, AutoScroll = false };
        bar.Controls.Add(new PictureBox { Image = W.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(28, 28), Margin = new Padding(2, 2, 4, 2) });
        bar.Controls.Add(new Label { Text = "YA-PROP  " + _st.MyCall + " " + _st.MyLoc, Font = W.MakeFont(10, FontStyle.Bold), ForeColor = W.C(W.Th.BandFg), AutoSize = true, Margin = new Padding(2, 8, 14, 2) });
        Label L(string t) => new Label { Text = t, ForeColor = W.C(W.Th.BandFg), AutoSize = true, Margin = new Padding(3, 8, 2, 2) };
        bar.Controls.Add(L("Aggiornamento"));
        bar.Controls.Add(W.Combo(AppState.RefreshChoices.Select(m => m + " min"), Array.IndexOf(AppState.RefreshChoices, _st.RefreshMin), i => _st.SetRefresh(AppState.RefreshChoices[i]), 70));
        bar.Controls.Add(_bandLabel = L(_st.BandLabel));
        bar.Controls.Add(_bandCombo = W.Combo(AppState.BandChoices, _st.BandChoice, i => { _st.ChooseBand(i); SyncBand(); _prop?.ShowAnt(); }, 70));
        _tips.SetToolTip(_bandCombo, YaProp.Core.L.T("Auto: la banda segue la radio. Da dove si legge (programma digitale via UDP, Log4OM, OmniRig o rigctld) si sceglie in Impostazioni › Radio."));
        bar.Controls.Add(W.Button("Aggiorna ora", () => _st.RefreshNow(true), true));
        bar.Controls.Add(W.Button("Vista intera", () => _map.ResetView()));
        bar.Controls.Add(W.Button("Impostazioni", () => OpenSettings()));
        bar.Controls.Add(W.Button("About", () => { using (var f = new AboutForm()) f.ShowDialog(this); }));
        foreach (var (t, url) in new[] { ("GitHub", "https://github.com/ic8tem/YA-PROP"), ("♥ Ko-fi", "https://ko-fi.com/ic8tem") })
        {
            var bl = W.Button(t, () => W.Open(url));
            _tips.SetToolTip(bl, url);
            bar.Controls.Add(bl);
        }
        // grandezza dell'interfaccia 80-150% (carattere Inter, 8 punti al 100%), come in YA-NEC
        var gl = new Label { Text = YaProp.Core.L.F("Grandezza {0} %", _st.UiScale), ForeColor = W.C(W.Th.BandFg), AutoSize = true, Margin = new Padding(14, 8, 2, 2) };
        var gs = new TrackBar { Minimum = 8, Maximum = 15, Value = Math.Max(8, Math.Min(15, _st.UiScale / 10)), TickFrequency = 1, SmallChange = 1, LargeChange = 1,
                                Width = 120, AutoSize = false, Height = 28, BackColor = W.C(W.Th.Band), Margin = new Padding(2, 2, 2, 0) };
        W.GuardWheel(gs);
        _tips.SetToolTip(gs, YaProp.Core.L.T("Grandezza dell'interfaccia e delle scritte sulla mappa, dall'80 al 150 %. Si salva in YA-PROP.ini."));
        gs.ValueChanged += (_, _) =>
        {
            int v = gs.Value * 10;
            if (v == _st.UiScale) return;
            double old = W.Factor;
            _st.UiScale = v; _st.SaveSettings();
            W.SetFactor(_st.UiFactor);
            gl.Text = YaProp.Core.L.F("Grandezza {0} %", v);
            Rescale(old, W.Factor);
        };
        bar.Controls.Add(gl);
        bar.Controls.Add(gs);
        return bar;
    }

    Label _hourText; TrackBar _hour; Button _play; bool _hourSync;
    PropPanel _activity, _activityCw, _heard, _atlas;

    /// <summary>La tendina e l'etichetta della banda secondo lo stato: con «Auto» la banda la sceglie la radio.</summary>
    void SyncBand()
    {
        if (_bandLabel == null) return;
        if (_bandLabel.Text != _st.BandLabel) _bandLabel.Text = _st.BandLabel;
        if (_bandCombo.SelectedIndex != _st.BandChoice) _bandCombo.SelectedIndex = _st.BandChoice;   // cambiata da un clic che sintonizza
        if (_bandShown != _st.BandFilter) { _bandShown = _st.BandFilter; _prop?.ShowAnt(); }
    }
    Label _bandLabel; string _bandShown;
    ComboBox _kind, _bandCombo; CheckBox _cover;
    void IotaDialog() { using (var f = new IotaForm(_st)) f.ShowDialog(Front); _map.Invalidate(); }

    void SelectKind() => _kind.SelectedIndex = Array.IndexOf(YaProp.Core.Prop.CoverageKind.All, _st.CoverageKindSel);

    /// <summary>Cursore dell'ora, scritta e pulsante secondo lo stato (l'animazione li muove da sola).</summary>
    void SyncHour()
    {
        if (_hour == null) return;
        _hourSync = true;
        _hour.Value = _st.CoverageHourNow;
        _hourSync = false;
        _hourText.Text = _st.CoverageHourNow.ToString("00") + " UTC · " + PropRenderer.LocalHour(_st.CoverageHourNow) + " " + L.T("loc.");
        var t = _st.CoveragePlay ? L.T("Ferma") : L.T("Anima 24 ore") + (_st.CoverageBusy && _st.CoverageReady > 1 ? " " + _st.CoverageReady + "/24" : "");
        if (_play.Text != t) _play.Text = t;
    }

    void BuildLayers(FlowLayoutPanel p)
    {
        void Redraw() { _st.SaveSettings(); _map.Invalidate(); }
        Control Ind(Control c) => Indent(c);

        // nel fascione solo quello che si cambia guardando la mappa; il resto sta nelle Impostazioni (richiesta di IC8TEM, 23/12/2026)
        p.Controls.Add(W.Section("Mappa"));
        var pj = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        pj.Controls.Add(W.Label("Proiezione"));
        pj.Controls.Add(W.Combo(AppState.ProjNames, _st.ProjChoice, i => { _st.ProjChoice = i; Redraw(); }, 170));
        p.Controls.Add(pj);
        p.Controls.Add(W.Section("La mia stazione"));
        foreach (var c in _prop.Station) p.Controls.Add(c);

        p.Controls.Add(W.Section("Livelli della mappa"));
        p.Controls.Add(_cover = W.Check("Mappa della previsione", _st.LayerCoverage, v => { _st.LayerCoverage = v; if (!v) _st.SetCoveragePlay(false); _st.SaveSettings(); _st.RequestCoverage(); _map.Invalidate(); }, _tips,
            "«Qualità della propagazione»: che cosa passa sulla banda scelta in alto con 100 W e un'antenna isotropa. «Dove arrivo io»: fin dove basta la mia stazione, con antenna, altezza, potenza e modo scritti in «La mia stazione». Senza una banda scelta si vedono i 20 m; con i 6 m, la probabilità dello strato Es."));
        p.Controls.Add(Ind(_kind = W.Combo(YaProp.Core.Prop.CoverageKind.Names, Array.IndexOf(YaProp.Core.Prop.CoverageKind.All, _st.CoverageKindSel), i => { _st.CoverageKindSel = YaProp.Core.Prop.CoverageKind.All[i]; _st.SaveSettings(); _st.RequestCoverage(); }, 205)));
        // ora: cursore, animazione, ritorno all'adesso
        var hr = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _hourText = new Label { AutoSize = true, MinimumSize = new Size(96, 22), Font = W.UiBold, TextAlign = ContentAlignment.MiddleLeft };
        _hour = new TrackBar { Minimum = 0, Maximum = 23, TickFrequency = 6, LargeChange = 1, Value = _st.CoverageHourNow, Width = 110, Height = 30, AutoSize = false };
        W.GuardWheel(_hour);
        _tips.SetToolTip(_hour, L.T("Ora UTC della mappa: la previsione vale per ogni ora del giorno. Con un'altra ora la greyline la segue e i dati in diretta si nascondono."));
        _hour.ValueChanged += (_, _) => { if (!_hourSync) { _st.SetCoveragePlay(false); _st.SetCoverageHour(_hour.Value); } };
        hr.Controls.Add(_hourText); hr.Controls.Add(_hour);
        p.Controls.Add(Ind(hr));
        var hb = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _play = W.Button("Anima 24 ore", () => { _st.SetCoveragePlay(!_st.CoveragePlay); SyncHour(); });
        hb.Controls.Add(_play); hb.Controls.Add(W.Button("Adesso", () => { _st.SetCoveragePlay(false); _st.SetCoverageHour(-1); SyncHour(); }));
        p.Controls.Add(Ind(hb));
        p.Controls.Add(W.Check("Ionosonde GIRO (foEs, foF2)", _st.LayerGiro, v => { _st.LayerGiro = v; Redraw(); }, _tips, "Stazioni della rete GIRO (lgdc.uml.edu), aggiornate ogni 15 minuti: triangolo del colore della foEs, con foF2 e MUF(3000) nel suggerimento. Correggono la foEs prevista e, se manca KC2G, danno l'SSN effettivo."));
        p.Controls.Add(W.Check("Propagazione KC2G", _st.LayerKc2g, v => { _st.LayerKc2g = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.Invalidate(); }, _tips, "prop.kc2g.com: curve della MUF(3000) o della foF2 e valori delle ionosonde"));
        p.Controls.Add(W.Check("Greyline (giorno/notte)", _st.LayerGreyline, v => { _st.LayerGreyline = v; Redraw(); }));
        p.Controls.Add(W.Check("Aurora NOAA (OVATION)", _st.LayerAurora, v => { _st.LayerAurora = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.Invalidate(); }, _tips, "Probabilità di aurora del NOAA SWPC, ridisegnata in Mercatore e in azimutale"));
        var more = W.Button("Altre opzioni…", () => OpenSettings()); more.Margin = new Padding(3, 12, 3, 3);
        p.Controls.Add(more);
    }

    static Control Indent(Control c) { c.Margin = new Padding(22, c.Margin.Top, 3, c.Margin.Bottom); return c; }

    // ------------------------------------------------------------------ linguette delle Impostazioni

    (string Title, FlowLayoutPanel Content)[] _live;
    /// <summary>La finestra delle impostazioni, se è aperta.</summary>
    SettingsForm _set;
    Label _qlogInfo; bool _tagsFill;

    /// <summary>La finestra che sta davanti: le finestrelle aperte dalle Impostazioni si appoggiano a quella.</summary>
    Form Front => _set ?? (Form)this;

    /// <summary>Impostazioni a linguette: quelle vive valgono subito; indirizzi, porte e log si salvano nella finestra.</summary>
    void OpenSettings(bool tour = false)
    {
        if (_set != null) { _set.Activate(); return; }
        _tagsFill = true; FillLotwTags(); _tagsFill = false;   // nel log possono esserci bande nuove
        int logs = StationLogs.Lines(_st.LogSources).Count();
        _qlogInfo.Text = (string.IsNullOrEmpty(_st.QLogPath) ? L.T("qlog.db: posizione standard di QLog") : _st.QLogPath) + (logs > 0 ? $" · altri log: {logs}" : "");
        _set = new SettingsForm(_st, _live);
        if (tour)
        {
            // prova automatica: senza bloccare, al centro della finestra principale (CenterParent vale solo per le finestre modali)
            _set.StartPosition = FormStartPosition.Manual;
            _set.Location = new Point(Left + Math.Max(0, (Width - _set.Width) / 2), Top + Math.Max(0, (Height - _set.Height) / 2));
            _set.FormClosed += (_, _) => { _set = null; _map.Invalidate(); };
            _set.Show(this);
            return;
        }
        try { _set.ShowDialog(this); }
        finally { _set.Dispose(); _set = null; }   // Dispose stacca prima le linguette vive
        _map.Invalidate();
    }

    FlowLayoutPanel StationOptions()
    {
        var p = W.Column();
        foreach (var c in _prop.More) p.Controls.Add(c);
        return p;
    }

    FlowLayoutPanel CalcOptions()
    {
        var p = W.Column();
        foreach (var c in _prop.Calc) p.Controls.Add(c);
        p.Controls.Add(W.Row(W.Label("Opacità della previsione", false, W.Th.Muted), Track(_st.CoverageAlpha, v => { _st.CoverageAlpha = v; _st.SaveSettings(); _map.Invalidate(); })));
        return p;
    }

    FlowLayoutPanel MapOptions()
    {
        var p = W.Column();
        void Redraw() { _st.SaveSettings(); _map.Invalidate(); }
        p.Controls.Add(W.Check("Quadrati WWL (locatori)", _st.LayerGrid, v => { _st.LayerGrid = v; Redraw(); }, "Griglia Maidenhead: campi, e quadrati quando si ingrandisce"));
        p.Controls.Add(W.Check("Paesi DXCC", _st.LayerDxcc, v => { _st.LayerDxcc = v; Redraw(); }, "Prefisso di ogni paese DXCC, da cty.dat; ingrandendo compare anche il nome"));
        p.Controls.Add(W.Check("Call area", _st.LayerAreas, v => { _st.LayerAreas = v; Redraw(); }, "Le call area dei paesi in cui la cifra dice la zona (W6, JA8, I8…): si vedono ingrandendo la mappa"));
        p.Controls.Add(W.Check("Isole IOTA", _st.LayerIota, v => { _st.LayerIota = v; Redraw(); if (v && _st.Iota.Groups.Count == 0) IotaDialog(); }, "Riferimento di ogni gruppo IOTA ingrandendo la mappa; nella riga in basso, i gruppi che possono comprendere il punto sotto il mouse"));
        p.Controls.Add(Indent(W.Button("Elenco IOTA…", IotaDialog)));
        p.Controls.Add(W.Check("Chi mi ha sentito, sulla mappa", _st.LayerHeard, v => { _st.LayerHeard = v; _st.SaveSettings(); _st.Rebuild(); }, "Un punto per ogni stazione che ti ha ricevuto nell'ultima ora, col colore dell'SNR. L'elenco completo è nella linguetta «Chi mi sente»."));
        p.Controls.Add(W.Check("Clic sulla mappa: destinazione, traiettoria SP e LP", _st.ClickPaths, v => { _st.ClickPaths = v; Redraw(); }));
        p.Controls.Add(W.Check("Indici e destinazione (in alto a destra)", _st.LayerStats, v => { _st.LayerStats = v; Redraw(); }));
        p.Controls.Add(W.Row(W.Label("Propagazione KC2G"),
            W.Combo(new[] { "MUF(3000)", "foF2" }, _st.Kc2gMetric == "fof2" ? 1 : 0, i => { _st.Kc2gMetric = i == 1 ? "fof2" : "mufd"; _st.SaveSettings(); if (_st.LayerKc2g) _st.RefreshNow(); }, 110),
            Track(_st.Kc2gAlpha, v => { _st.Kc2gAlpha = v; Redraw(); })));
        p.Controls.Add(W.Row(W.Label("Opacità dell'aurora", false, W.Th.Muted), Track(_st.AuroraAlpha, v => { _st.AuroraAlpha = v; Redraw(); })));
        p.Controls.Add(W.Section("Tema"));
        p.Controls.Add(W.Combo(new[] { "Chiaro (YA-NEC)", "Notte" }, _st.ThemeKey == "notte" ? 1 : 0, i => { _st.ThemeKey = i == 1 ? "notte" : "chiaro"; _map.Theme = Theme.Get(_st.ThemeKey); _prop?.SetTheme(_map.Theme); _activity.Theme = _activityCw.Theme = _heard.Theme = _map.Theme; _atlas.Theme = _map.Theme; _atlas.Invalidate(); _activity.Invalidate(); Redraw(); }, 170));
        return p;
    }

    /// <summary>Da dove si legge la banda «Auto» (richiesta di IK6BFH, 30/12/2026).</summary>
    FlowLayoutPanel RadioOptions()
    {
        var p = W.Column();
        TextBox Box(string t, int w, Action<string> set)
        {
            var b = new TextBox { Text = t, Width = w, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
            b.Leave += (_, _) => { set(b.Text.Trim()); _st.SaveSettings(); _st.ApplyRadio(); };
            return b;
        }
        p.Controls.Add(W.Label("Con la voce «Auto» della tendina Banda, YA-PROP segue la banda e il modo della radio.", false, W.Th.Muted));
        var rig = W.Row(W.Label("Radio di OmniRig"), W.Combo(new[] { "Rig 1", "Rig 2" }, _st.Radio.Rig - 1, i => { _st.Radio.Rig = i + 1; _st.SaveSettings(); _st.ApplyRadio(); }, 80));
        var net = W.Row(W.Label("Indirizzo e porta di rigctld"), Box(_st.Radio.Host, 110, v => { if (v != "") _st.Radio.Host = v; }), Box(_st.Radio.Port.ToString(), 50, v => { if (int.TryParse(v, out var n) && n > 0 && n < 65536) _st.Radio.Port = n; }));
        var l4 = W.Row(W.Label("Indirizzo e porta di Log4OM"), Box(_st.Radio.L4Host, 110, v => { if (v != "") _st.Radio.L4Host = v; }), Box(_st.Radio.L4PortNow.ToString(), 50, v => { if (int.TryParse(v, out var n) && n > 0 && n < 65536 && n != _st.Radio.L4PortNow) _st.Radio.L4Port = n; }));
        void Show() { l4.Visible = _st.RadioSource == RadioLink.Log4OmUdp; rig.Visible = _st.RadioSource == RadioLink.OmniRig; net.Visible = _st.RadioSource == RadioLink.Rigctld; }
        p.Controls.Add(W.Row(W.Label("Banda e modo da"), W.Combo(RadioLink.SourceNames, Array.IndexOf(RadioLink.Sources, _st.RadioSource), i => { _st.RadioSource = RadioLink.Sources[i]; _st.SaveSettings(); Show(); _st.ApplyRadio(); }, 230)));
        p.Controls.Add(Indent(l4)); p.Controls.Add(Indent(rig)); p.Controls.Add(Indent(net)); Show();
        p.Controls.Add(W.Check("Segui anche il modo (FT8, FT4, CW, SSB)", _st.ModeFollow, v => { _st.ModeFollow = v; _st.SaveSettings(); }));
        p.Controls.Add(W.Check("Clic su una stazione della mappa: sintonizza la radio", _st.ClickTune, v => { _st.ClickTune = v; _st.SaveSettings(); _st.ApplyRadio(); _map.Invalidate(); }, "Una tua decodifica, o una stazione che ti ha sentito: la radio va sulla sua frequenza e la mappa passa alla sua banda. Serve Log4OM, OmniRig o rigctld. Mentre trasmetti la frequenza non cambia."));
        p.Controls.Add(W.Check("La stazione scelta nel programma digitale diventa la destinazione", _st.DestFollow, v => { _st.DestFollow = v; _st.SaveSettings(); _st.ApplyRadio(); }, "Il nominativo «DX Call» di NBMODES, WSJT-X, JTDX o MSHV, letto via UDP: la previsione si calcola subito verso quella stazione"));
        p.Controls.Add(W.Label("Log4OM 2 dice frequenza e modo della radio che sta usando, con qualunque sistema la comandi. Nelle sue impostazioni il controllo remoto (UDP) deve essere acceso.", false, W.Th.Muted));
        p.Controls.Add(W.Label("Con YA-GT o Log4OM aperti la porta UDP è una sola: fai inoltrare i messaggi da YA-GT e scrivi qui la porta dell'inoltro (Impostazioni › UDP).", false, W.Th.Muted));
        return p;
    }

    FlowLayoutPanel SpotOptions()
    {
        var p = W.Column();
        // gli spot sono solo un dato per la correzione: di serie basta PSKReporter
        p.Controls.Add(W.Label("Gli spot servono a confrontare la previsione con chi ti ha sentito e chi hai sentito nell'ultima ora, a contare l'attività FT8 e CW dei dintorni e all'elenco «Chi mi sente».", false, W.Th.Muted));
        p.Controls.Add(W.Check("Attività FT8 e CW delle stazioni vicine", _st.ActivityOn, v => _st.SetActivity(v, _st.ActivityKm), "Conta gli spot FT8 fra le stazioni vicine e il resto del mondo, nella linguetta «Attività FT8». Sulla mappa non si disegna niente. Con PSKReporter usa più traffico di rete, tanto più quanto è grande il raggio."));
        var rr = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        rr.Controls.Add(W.Label("Raggio", false, W.Th.Muted));
        rr.Controls.Add(W.Combo(AppState.ActivityKmChoices.Select(k => k + " km"), Array.IndexOf(AppState.ActivityKmChoices, _st.ActivityKm), i => _st.SetActivity(_st.ActivityOn, AppState.ActivityKmChoices[i]), 80));
        p.Controls.Add(Indent(rr));
        p.Controls.Add(W.Check("PSKReporter (MQTT)", _st.SrcPsk, v => { _st.SrcPsk = v; _st.SaveSettings(); _st.ApplySources(); }, "mqtt.pskreporter.info, più lo storico dell'ultima ora via HTTP"));
        p.Controls.Add(_rbnBox = W.Check("Reverse Beacon Network", _st.SrcRbn, v => { _st.SrcRbn = v; _st.SaveSettings(); _st.ApplySources(); }, "telnet.reversebeacon.net porte 7000 (CW/RTTY) e 7001 (FT8/FT4)"));
        p.Controls.Add(W.Check("DM4X (cluster telnet)", _st.SrcDm4x, v => { _st.SrcDm4x = v; _st.SaveSettings(); _st.ApplySources(); }, "Cluster di spot PSKReporter, con i locatori dei due capi. Un cluster accetta un solo collegamento per nominativo: se è aperto anche YA-GT, lascialo spento."));
        p.Controls.Add(W.Check("Cluster DX, a scelta:", _st.SrcCl2, v => { _st.SrcCl2 = v; _st.SaveSettings(); _st.ApplySources(); }, "I 58 nodi ricontrollati per YA-CONTEST, DXMAPS e due indirizzi miei. Un nodo alla volta: gli spot servono alla correzione e all'attività FT8."));
        var cl = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = W.Ui, Width = 205, DropDownWidth = 360 };
        W.GuardWheel(cl);
        var nodes = new List<ClusterNode>();
        void ClusterTip() { var n = _st.Cluster; W.LiveTip(cl, (n.Address + "  " + n.Software + (n.Note != "" ? "\n" + n.Note : "")).Trim()); }
        void FillClusters()
        {
            nodes = _st.ClusterNodes();
            cl.Items.Clear();
            foreach (var n in nodes) cl.Items.Add(n.Title);
            cl.SelectedIndex = Math.Max(0, nodes.FindIndex(n => n.Id == _st.Cluster.Id));
            ClusterTip();
        }
        FillClusters();
        cl.SelectedIndexChanged += (_, _) => { if (cl.SelectedIndex >= 0 && nodes[cl.SelectedIndex].Id != _st.ClusterId) { _st.SetCluster(nodes[cl.SelectedIndex].Id); ClusterTip(); } };
        p.Controls.Add(Indent(cl));
        p.Controls.Add(Indent(W.Check("Rete skimmer", _st.Cl2Skimmer, v => _st.SetSkimmer(v), "Accende o spegne gli spot automatici del cluster scelto, con i comandi del suo programma (DX Spider, CC Cluster, AR-Cluster)")));
        p.Controls.Add(Indent(W.Button("Indirizzi miei…", () => { using (var f = new OwnClusterForm(_st)) f.ShowDialog(Front); FillClusters(); })));
        return p;
    }

    FlowLayoutPanel LogOptions()
    {
        var p = W.Column();
        void Redraw() { _st.SaveSettings(); _map.Invalidate(); }
        void Rebuild() { _st.SaveSettings(); _st.Rebuild(); }
        p.Controls.Add(W.Check("Le mie decodifiche (UDP)", _st.LayerDecodes, v =>
        {
            _st.LayerDecodes = v;
            if (v && !_st.UdpEnabled && _udpBox != null) _udpBox.Checked = true;   // di serie l'ascolto UDP è spento: il livello lo accende
            Rebuild();
        }, "Decodifiche di WSJT-X/JTDX/MSHV ricevute via UDP: nuvoletta ovale"));
        _udpBox = W.Check("Ascolto UDP (WSJT-X, JTDX, MSHV)", _st.UdpEnabled, v => { _st.UdpEnabled = v; _st.ApplySources(); Rebuild(); }, "Porta e inoltro UDP in Impostazioni");
        p.Controls.Add(Indent(_udpBox));
        var age = W.Combo(AppState.AgeChoices.Select(m => m < 60 ? m + " min" : m / 60 + " h"), Array.IndexOf(AppState.AgeChoices, _st.AgeMin), i => { _st.AgeMin = AppState.AgeChoices[i]; Rebuild(); }, 70);
        W.LiveTip(age, L.T("Per quanto tempo le decodifiche restano sulla mappa"));
        p.Controls.Add(Indent(age));
        p.Controls.Add(Indent(W.Check("Nominativo nei fumetti", _st.BubbleCalls, v => { _st.BubbleCalls = v; Redraw(); })));
        p.Controls.Add(Indent(W.Check("Percorsi (cerchio massimo)", _st.LayerPaths, v => { _st.LayerPaths = v; Redraw(); })));
        p.Controls.Add(W.Check("Quadrati (LoTW + log)", _st.LayerLotw, v => { _st.LayerLotw = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _st.Rebuild(); }, "Arancio = lavorato, verde = LoTW, blu = QSL, grigio = confermato su tutte le bande 80-10 m (esclusi i 60 m)"));
        _lotwTag = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = W.Ui, Width = 190 };
        W.GuardWheel(_lotwTag);
        FillLotwTags();
        _lotwTag.SelectedIndexChanged += (_, _) => { if (!_tagsFill && _lotwTag.SelectedIndex >= 0 && _lotwTag.SelectedIndex < _lotwTags.Count) { _st.LotwTag = _lotwTags[_lotwTag.SelectedIndex]; Rebuild(); } };
        p.Controls.Add(Indent(_lotwTag));
        p.Controls.Add(Indent(W.Check("Solo confermati", _st.LotwOnlyConfirmed, v => { _st.LotwOnlyConfirmed = v; Rebuild(); })));
        var lb = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        lb.Controls.Add(W.Button("Scarica da LoTW…", () => { using (var f = new LotwForm(_st)) f.ShowDialog(Front); FillLotwTags(); _st.Rebuild(); }));
        lb.Controls.Add(W.Button("Apri ADIF…", OpenAdif));
        p.Controls.Add(Indent(lb));
        p.Controls.Add(W.Check("QSO dei log (QLog e altri)", _st.LayerQLog, v => { _st.LayerQLog = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.Invalidate(); }, "Legge qlog.db e gli altri log scelti nelle Impostazioni (copie in sola lettura): quadratini verdi = LoTW, blu = QSL, arancio = lavorato"));
        p.Controls.Add(Indent(_qlogInfo = W.Label("", false, W.Th.Muted)));
        _qlogInfo.UseMnemonic = false;
        return p;
    }

    TrackBar Track(int value, Action<int> changed)
    {
        var t = new TrackBar { Minimum = 10, Maximum = 100, TickFrequency = 10, Value = Math.Max(10, Math.Min(100, value)), Width = 170, Height = 30, AutoSize = false };
        W.GuardWheel(t);
        W.LiveTip(t, L.T("Opacità"));
        t.ValueChanged += (_, _) => changed(t.Value);
        return t;
    }

    void FillLotwTags()
    {
        var keep = _st.LotwTag;
        _lotwTag.Items.Clear(); _lotwTags.Clear();
        void Add(string tag, string title) { _lotwTags.Add(tag); _lotwTag.Items.Add(title); }
        Add("BAND", L.T("Banda scelta in alto")); Add("ALL", L.T("Tutte le bande")); Add("G:1", "HF 80-10 m");
        foreach (var b in _st.Lotw.BandsPresent(_st.LogQsos()).Where(Bands.InScope)) Add("B:" + b, b);
        var idx = _lotwTags.IndexOf(keep);
        _lotwTag.SelectedIndex = idx >= 0 ? idx : 0;
    }

    void OpenAdif()
    {
        using (var d = new OpenFileDialog { Title = L.T("Apri file ADIF del log"), Filter = "ADIF (*.adi;*.adif)|*.adi;*.adif|" + L.T("Tutti i file") + "|*.*", Multiselect = true })
        {
            if (d.ShowDialog(Front) != DialogResult.OK) return;
            foreach (var f in d.FileNames)
                try { _st.Lotw.Merge(File.ReadAllBytes(f), false, Path.GetFileName(f)); } catch (Exception ex) { _status.Text = "ADIF: " + ex.Message; }
        }
        FillLotwTags();
        _st.Rebuild();
    }

    void StartTour()
    {
        var env = Environment.GetEnvironmentVariable("YAPROP_TOUR");
        if (string.IsNullOrEmpty(env) || !int.TryParse(env, out var sec) || sec <= 0) return;
        int step = 0;
        var t = new Timer { Interval = sec * 1000 };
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
                case 4: _st.Prop.AntModel = YaProp.Core.Prop.AntModels.Yagi2 + 1; _st.Prop.AntHeight = 15; _st.StationEdited(); _st.Prop.Compare = true; _st.SetDestText("FN31", out _); _tabs.SelectedIndex = 1; break;
                case 5: _tourWin = _prop.TourBandDialog(); break;
                // mappa con la copertura VOACAP dei 40 m e la destinazione
                case 6: try { _tourWin?.Close(); } catch { } _tabs.SelectedIndex = 0; _st.LayerLotw = false; _st.LayerDecodes = false; _st.UdpEnabled = false; _st.BandFilter = "40m"; _st.LayerCoverage = true; _st.Rebuild(); _st.RequestCoverage(); break;
                // mappe per banda e attività FT8
                case 7: _tabs.SelectedIndex = 5; break;
                case 8: _tabs.SelectedIndex = 2; break;
                case 9: _st.Prop.TerrainLoc = "JN70cn55"; _prop.ShowTerrain(true); break;
                case 10: case 11: case 12: break;   // tempo per scaricare le quote e calcolare
                case 13: foreach (var o in OwnedForms) o.Close(); OpenSettings(true); break;
                // chiusa e riaperta: le linguette vive devono tornare intere
                case 14: _set?.Close(); OpenSettings(true); _set.ShowPage(3); break;
                case 15: _set?.ShowPage(4); break;
                default: t.Stop(); break;
            }
            _map.Invalidate();
        };
        t.Start();
    }
}

/// <summary>Avviso dell'aggiornamento pronto: "Più tardi" è il pulsante predefinito; se viene dal controllo automatico non si attiva.</summary>
public sealed class UpdateAskForm : Form
{
    readonly bool _activate;
    public event Action Install;
    protected override bool ShowWithoutActivation => !_activate;

    public UpdateAskForm(string text, bool activate)
    {
        _activate = activate;
        Text = L.T("YA-PROP — aggiornamento");
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterParent;
        Font = W.Ui; BackColor = W.C(W.Th.Page);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(14);
        var msg = new Label { Text = text, AutoSize = true, MaximumSize = new Size(440, 0), Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 10) };
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Top };
        var later = W.Button(L.T("Più tardi"), () => Close(), true);
        var yes = W.Button(L.T("Installa adesso"), () => { Close(); Install?.Invoke(); });
        row.Controls.Add(later); row.Controls.Add(yes);
        Controls.Add(row); Controls.Add(msg);
        AcceptButton = later; CancelButton = later;
    }
}

/// <summary>
/// Impostazioni a linguette. Le prime vengono dalla finestra principale, valgono subito e si riusano a ogni apertura; UDP, log, lingua e
/// aggiornamenti si confermano con «Salva».
/// </summary>
public sealed class SettingsForm : Form
{
    readonly TabControl _pages;
    readonly List<FlowLayoutPanel> _hosts = new List<FlowLayoutPanel>();
    readonly List<Control> _live = new List<Control>(), _tipped = new List<Control>();
    readonly ToolTip _tip = new ToolTip { AutoPopDelay = 20000 };
    readonly Panel _foot;
    readonly Label _hint, _err;
    readonly FlowLayoutPanel _buttons;

    public SettingsForm(AppState st, (string Title, FlowLayoutPanel Content)[] live)
    {
        Text = "YA-PROP — impostazioni";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.Sizable; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;   // le linguette vive passano da una finestra all'altra: non vanno ingrandite ogni volta
        Font = W.Ui;
        BackColor = W.C(W.Th.Page);
        double k = st.UiScale / 100.0;
        var area = Screen.PrimaryScreen.WorkingArea;
        ClientSize = new Size(Math.Min((int)(640 * k), area.Width - 40), Math.Min((int)(580 * k), area.Height - 60));
        MinimumSize = new Size(420, 340);

        TextBox Box(string text, int w) => new TextBox { Text = text, Width = (int)(w * Math.Max(1, k)), Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
        CheckBox Chk(string t, bool on) => W.Check(t, on, _ => { });
        Label Muted(string t) => W.Label(t, false, W.Th.Muted);
        var ci = CultureInfo.InvariantCulture;
        FlowLayoutPanel udp = Host(), log = Host(), prog = Host();
        _err = W.Label("", false, 0xFFB22222); _err.UseMnemonic = false;
        var err = _err;

        // --- UDP
        var addr = Box(st.Udp.ListenAddress, 140); var port = Box(st.Udp.ListenPort.ToString(ci), 70);
        var fwd = Chk("Rimbalzo UDP: inoltra i pacchetti e riporta indietro le risposte", st.Udp.Forward);
        var fwdHost = Box(st.Udp.ForwardHost, 140); var fwdPort = Box(st.Udp.ForwardPort.ToString(ci), 70);
        var fwdTo = Box(st.Udp.ForwardTo, 330);
        SetTip(fwdTo, L.T("facoltative: 127.0.0.1:2333, 192.168.1.20:2237"));
        udp.Controls.Add(W.Section("Decodifiche UDP (protocollo WSJT-X: WSJT-X, JTDX, MSHV)"));
        udp.Controls.Add(W.Row(W.Label("Ricezione: ascolta su"), addr, W.Label("porta"), port));
        udp.Controls.Add(Muted("Per l'indirizzo multicast (es. 224.0.0.1) YA-PROP si unisce al gruppo; con 127.0.0.1 la porta non può essere la stessa di un altro programma in ascolto."));
        udp.Controls.Add(fwd);
        udp.Controls.Add(W.Row(W.Label("Ritrasmissione: verso"), fwdHost, W.Label("porta"), fwdPort));
        udp.Controls.Add(W.Row(W.Label("Altre destinazioni"), fwdTo));
        udp.Controls.Add(Muted("La destinazione principale è di solito QLog; nelle altre puoi aggiungere host:porta separati da virgola (GridTracker, JTAlert). I pacchetti passano identici, QSO registrati compresi, quindi QLog scrive il QSO da solo; le risposte (doppio clic, evidenziazioni) tornano al programma digitale. In QLog metti come porta WSJT-X la stessa porta di ritrasmissione."));
        udp.Controls.Add(W.Button("Verifica UDP…", () => { using (var f = new UdpCheckForm(st)) f.ShowDialog(this); }));
        var udpStart = Chk("Controlla all'avvio le impostazioni UDP degli altri programmi", st.UdpCheckAtStart);
        udp.Controls.Add(udpStart);
        var u2 = W.Combo(new[] { "non toccarla, solo avvisi", "mandala a", "spegnila" }, st.Udp2Mode == "set" ? 1 : st.Udp2Mode == "off" ? 2 : 0, _ => { }, (int)(170 * Math.Max(1, k)));
        var u2h = Box(st.Udp2Host, 110); var u2p = Box(st.Udp2Port.ToString(ci), 56);
        udp.Controls.Add(W.Row(W.Label("UDP secondaria (ADIF)"), u2, u2h, W.Label("porta"), u2p));
        udp.Controls.Add(Muted("Porta solo l'ADIF dei QSO a un altro log (Log4OM, N1MM, HRD…). Di base YA-PROP non la tocca e segnala solo le scelte fuorvianti."));

        // --- log (sotto le scelte vive di «Decodifiche e log»)
        var qlog = Box(st.QLogPath, 380);
        log.Controls.Add(W.Section("Log di QLog"));
        log.Controls.Add(W.Row(qlog, W.Button("Sfoglia…", () => { using (var d = new OpenFileDialog { Title = L.T("Database di QLog (qlog.db)"), Filter = "qlog.db|*.db|" + L.T("Tutti i file") + "|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) qlog.Text = d.FileName; })));
        log.Controls.Add(Muted("Vuoto = posizione standard di QLog (%LOCALAPPDATA%\\hamradio\\QLog\\qlog.db). Il file di QLog non viene mai modificato: si legge una copia."));
        log.Controls.Add(W.Section("Altri log di stazione"));
        var logs = new TextBox { Text = st.LogSources.Replace("\n", "\r\n"), Size = new Size(530, (int)(100 * Math.Max(1, k))), Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", (float)(8.5 * k)) };
        void AddLine(string l) { var t = logs.Text.TrimEnd(); if (!StationLogs.Lines(t).Contains(l)) logs.Text = (t == "" ? "" : t + "\r\n") + l; }
        log.Controls.Add(logs);
        log.Controls.Add(W.Row(
            W.Button("Aggiungi file…", () => { using (var d = new OpenFileDialog { Multiselect = true, Filter = L.T("Log (ADIF, Cabrillo, SQLite, Access)") + "|*.adi;*.adif;*.adx;*.log;*.cbr;*.SQLite;*.s3db;*.db;*.dat;*.sql;*.mdb;*.accdb|" + L.T("Tutti i file") + "|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) foreach (var f in d.FileNames) AddLine(f); }),
            W.Button("Trova i log sul computer", () => { var found = StationLogs.FindKnown(); foreach (var f in found) AddLine(f); if (found.Count == 0) err.Text = L.T("Nessun log trovato nelle cartelle abituali."); }),
            W.Button("+ MySQL", () => AddLine("mysql: server=localhost;port=3306;database=NOME;user=UTENTE;password=PASSWORD")),
            W.Button("+ Wavelog / Cloudlog", () => AddLine("wavelog: https://INDIRIZZO CHIAVE_API ID_STAZIONE")),
            W.Button("+ QRZ", () => AddLine("qrz: CHIAVE_API_LOGBOOK"))));
        log.Controls.Add(Muted("Uno per riga (# = spenta): file ADIF, Cabrillo, SQLite o Access, oppure mysql:, wavelog:, qrz:. I file si rileggono quando cambiano, i log in rete ogni 30 minuti. I file degli altri programmi non vengono mai modificati."));

        // --- programma
        prog.Controls.Add(W.Section("Aggiornamento automatico"));
        var auto = Chk(L.F("Aggiornamento automatico dal GitHub (ogni {0} minuti)", Updater.IntervalMinutes), Updater.Enabled);
        prog.Controls.Add(auto);
        prog.Controls.Add(W.Button("Controlla adesso", async () => await Updater.CheckAsync(true)));
        var upd = Muted(L.F("Stato: {0}", L.T(Updater.Status)));
        // si passa dalla finestra e non dalla scritta, che non ha handle finché la linguetta non è stata aperta
        Action<string> onChange = t => { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(() => upd.Text = L.F("Stato: {0}", L.T(t)))); } catch { } };
        Updater.Changed += onChange;
        Disposed += (_, _) => Updater.Changed -= onChange;
        prog.Controls.Add(upd);
        prog.Controls.Add(W.Section("Lingua"));
        var lang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Font = W.Ui };
        foreach (var n in L.All) lang.Items.Add(n[1]);
        lang.SelectedIndex = Math.Max(0, L.IndexOf(L.Code));
        W.GuardWheel(lang);
        prog.Controls.Add(lang);
        prog.Controls.Add(Muted("La nuova lingua vale dal prossimo avvio del programma."));

        // --- in basso: errori, spiegazione, pulsanti
        var ok = W.Button("Salva", () =>
        {
            if (!int.TryParse(port.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pr) || pr <= 0 || pr > 65535) { err.Text = L.T("Porta UDP non valida."); return; }
            if (!System.Net.IPAddress.TryParse(addr.Text.Trim(), out _)) { err.Text = L.T("Indirizzo d'ascolto non valido."); return; }
            if (!int.TryParse(fwdPort.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fp) || fp <= 0 || fp > 65535) { err.Text = L.T("Porta di ritrasmissione non valida."); return; }
            var fh = fwdHost.Text.Trim();
            WsjtxUdp.ParseTargets(fh + ":" + fp + "," + fwdTo.Text, out var e2);
            if (fwd.Checked && e2 != "") { err.Text = L.F("Ritrasmissione: {0}", e2); return; }
            if (fwd.Checked && fp == pr && (fh == "127.0.0.1" || fh == "localhost" || fh == addr.Text.Trim())) { err.Text = L.T("La porta di ritrasmissione deve essere diversa da quella di ricezione."); return; }
            st.Udp.ListenAddress = addr.Text.Trim(); st.Udp.ListenPort = pr; st.Udp.Forward = fwd.Checked;
            st.Udp.ForwardHost = fh; st.Udp.ForwardPort = fp; st.Udp.ForwardTo = fwdTo.Text.Trim();
            st.QLogPath = qlog.Text.Trim();
            if (lang.SelectedIndex >= 0) st.S.Set("lingua", L.All[lang.SelectedIndex][0]);
            st.LogSources = string.Join("\n", StationLogs.Lines(logs.Text));
            st.UdpCheckAtStart = udpStart.Checked;
            if (u2.SelectedIndex == 1 && (!int.TryParse(u2p.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p2) || p2 <= 0 || p2 > 65535)) { err.Text = L.T("Porta della UDP secondaria non valida."); return; }
            st.Udp2Mode = u2.SelectedIndex == 1 ? "set" : u2.SelectedIndex == 2 ? "off" : "warn";
            st.Udp2Host = u2h.Text.Trim() == "" ? "127.0.0.1" : u2h.Text.Trim();
            if (int.TryParse(u2p.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p3) && p3 > 0 && p3 <= 65535) st.Udp2Port = p3;
            bool wasOn = Updater.Enabled;
            Updater.Enabled = auto.Checked;
            if (Updater.Enabled && !wasOn) Updater.Start(); else if (!Updater.Enabled) Updater.Stop();
            st.SaveSettings();
            st.RestartUdp();
            if (st.LayerQLog || st.LayerLotw) st.RefreshNow();
            DialogResult = DialogResult.OK;
            Close();
        }, true);
        var close = W.Button("Chiudi", Close);
        _hint = Muted("Le scelte valgono subito. Indirizzi, porte, file di log, lingua e aggiornamenti si confermano con «Salva».");
        _buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        _buttons.Controls.Add(close); _buttons.Controls.Add(ok);
        _foot = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = W.C(W.Th.Page) };
        _foot.Controls.Add(_hint); _foot.Controls.Add(_buttons); _foot.Controls.Add(_err);
        // niente AcceptButton: Invio in una casella delle linguette vive applica il valore, non salva e non chiude
        CancelButton = close;

        _pages = new TabControl { Dock = DockStyle.Fill, Font = W.Ui };
        foreach (var (title, _) in live)
        {
            var host = title == "Decodifiche e log" ? log : Host();
            AddPage(title, host);
        }
        AddPage("UDP", udp); AddPage("Programma", prog);
        // l'ultimo aggiunto si aggancia per primo: la fascia in basso, poi le linguette nel resto
        Controls.Add(_pages); Controls.Add(_foot);
        W.Translate(this);

        // le linguette vive si agganciano dopo la traduzione: sono già tradotte
        for (int i = 0; i < live.Length; i++)
        {
            var c = live[i].Content;
            _live.Add(c);
            _hosts[i].Controls.Add(c); _hosts[i].Controls.SetChildIndex(c, 0);
            Hint(c);
        }

        foreach (var h in _hosts) { var host = h; host.SizeChanged += (_, _) => FitHost(host); }
        _foot.SizeChanged += (_, _) => FitFoot();
        _err.TextChanged += (_, _) => FitFoot();
        _pages.SelectedIndexChanged += (_, _) => FitPages();
        Load += (_, _) => FitPages();
        FitPages();
    }

    void AddPage(string title, FlowLayoutPanel host)
    {
        var page = new TabPage(title);
        page.Controls.Add(host);
        _pages.TabPages.Add(page);
        _hosts.Add(host);
    }

    /// <summary>Pagina che scorre in verticale.</summary>
    static FlowLayoutPanel Host() => new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = W.C(W.Th.Page), Padding = new Padding(12, 6, 6, 8) };

    void Hint(Control c)
    {
        if (W.Tips.TryGetValue(c, out var t)) SetTip(c, t);
        foreach (Control x in c.Controls) Hint(x);
    }

    public void SetTip(Control c, string text)
    {
        if (!_tipped.Contains(c)) _tipped.Add(c);
        _tip.SetToolTip(c, text);
    }

    public void FitPages()
    {
        foreach (var h in _hosts) FitHost(h);
        FitFoot();
    }

    static void FitHost(FlowLayoutPanel h)
    {
        // si conta sempre il posto della barra verticale: la larghezza non cambia quando compare
        int room = h.Width - SystemInformation.VerticalScrollBarWidth - h.Padding.Horizontal - 4;
        if (room < 120) return;
        h.SuspendLayout();
        W.Fit(h, room);
        h.ResumeLayout(true);
    }

    void FitFoot()
    {
        int w = _foot.ClientSize.Width, y = 6;
        if (w < 100) return;
        _err.Visible = _err.Text != "";
        if (_err.Text != "")
        {
            _err.MaximumSize = new Size(w - 28, 0);
            _err.Location = new Point(14, y);
            y += _err.GetPreferredSize(new Size(w - 28, 0)).Height + 4;
        }
        var bs = _buttons.PreferredSize;
        int tw = Math.Max(120, w - bs.Width - 34);
        _hint.MaximumSize = new Size(tw, 0);
        int th = _hint.GetPreferredSize(new Size(tw, 0)).Height, h = Math.Max(th, bs.Height);
        _hint.Location = new Point(14, y + (h - th) / 2);
        _buttons.Location = new Point(w - bs.Width - 12, y + (h - bs.Height) / 2);
        if (_foot.Height != y + h + 8) _foot.Height = y + h + 8;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ActiveControl = null;   // la casella in cui si stava scrivendo riceve Leave e applica il valore
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        foreach (var o in OwnedForms) o.Close();   // «Terreno e lobi» aperta da qui
        base.OnFormClosed(e);
    }

    /// <summary>Apre una linguetta (per la prova automatica).</summary>
    public void ShowPage(int i) => _pages.SelectedIndex = i;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // prima di tutto si staccano le linguette vive (e i loro suggerimenti), altrimenti verrebbero distrutte con la finestra
            foreach (var c in _tipped) _tip.SetToolTip(c, null);
            _tipped.Clear();
            foreach (var c in _live) c.Parent?.Controls.Remove(c);
            _live.Clear();
            _tip.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Scaricamento del report ADIF da LoTW (la password non viene mai salvata).</summary>
public sealed class LotwForm : Form
{
    readonly CancellationTokenSource _cts = new CancellationTokenSource();

    public LotwForm(AppState st)
    {
        Text = "Scarica da LoTW";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(470, 268);
        Font = W.Ui;
        int y = 14;
        void Lab(string t, int yy) => Controls.Add(new Label { Text = t, AutoSize = true, Location = new Point(14, yy + 3) });
        Lab("Nome utente LoTW:", y);
        var user = new TextBox { Location = new Point(200, y), Width = 250, Text = st.S.Get("lotw_user", "") }; Controls.Add(user); y += 34;
        Lab("Password LoTW:", y);
        var pass = new TextBox { Location = new Point(200, y), Width = 250, UseSystemPasswordChar = true }; Controls.Add(pass); y += 34;
        Lab("Solo nominativo (facoltativo):", y);
        var own = new TextBox { Location = new Point(200, y), Width = 250, CharacterCasing = CharacterCasing.Upper, Text = st.S.Get("lotw_owncall", "") }; Controls.Add(own); y += 32;
        var remember = new CheckBox { Text = "Ricorda il nome utente (la password non viene mai salvata)", Location = new Point(14, y), Size = new Size(440, 24), Checked = st.S.GetBool("lotw_remember", true) }; Controls.Add(remember); y += 30;
        var info = new Label { Location = new Point(14, y), Size = new Size(440, 54), ForeColor = Color.DimGray, Text = "Vengono scaricati tutti i QSO caricati su LoTW, con i dettagli delle conferme (locatore del corrispondente). Con log grandi LoTW può impiegare qualche minuto." };
        Controls.Add(info); y += 62;
        var ok = new Button { Text = "Scarica", Location = new Point(254, y), Size = new Size(96, 30) };
        var cancel = new Button { Text = "Annulla", Location = new Point(356, y), Size = new Size(96, 30), DialogResult = DialogResult.Cancel };
        Controls.Add(ok); Controls.Add(cancel);
        AcceptButton = ok; CancelButton = cancel;
        FormClosing += (_, _) => { try { _cts.Cancel(); } catch { } };
        ok.Click += async (_, _) =>
        {
            if (user.Text.Trim() == "" || pass.Text == "") { info.Text = L.T("Inserisci nome utente e password di LoTW."); info.ForeColor = Color.DarkRed; return; }
            ok.Enabled = false;
            st.S.SetBool("lotw_remember", remember.Checked);
            st.S.Set("lotw_user", remember.Checked ? user.Text.Trim() : "");
            st.S.Set("lotw_owncall", own.Text.Trim());
            st.S.Save();
            var prog = new Progress<string>(m => { info.Text = m; info.ForeColor = Color.DimGray; });
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
                {
                    var e = await st.Lotw.DownloadAsync(http, user.Text, pass.Text, own.Text, prog, _cts.Token);
                    if (e != "") { info.Text = e; info.ForeColor = Color.DarkRed; ok.Enabled = true; return; }
                }
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { if (!IsDisposed) { info.Text = L.F("Errore di collegamento: {0}", ex.Message); info.ForeColor = Color.DarkRed; ok.Enabled = true; } }
        };
        W.Translate(this);
    }
}

/// <summary>About: autore, contatti, riconoscimenti.</summary>
public sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About YA-PROP";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(620, 600);
        Font = W.Ui;
        BackColor = W.C(W.Th.Page);
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16, 10, 10, 10) };
        var head = new Panel { Size = new Size(570, 80) };
        head.Controls.Add(new PictureBox { Image = W.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(0, 4, 72, 72) });
        head.Controls.Add(new Label { Text = "YA-PROP " + AppState.FullVersion + " (Windows 7)", Font = W.MakeFont(15, FontStyle.Bold), AutoSize = true, Location = new Point(84, 4) });
        head.Controls.Add(new Label { Text = "Propagazione HF: previsione VOACAP, MUF, greyline e aurora su una mappa a livelli", ForeColor = W.C(W.Th.Muted), AutoSize = true, Location = new Point(86, 36) });
        head.Controls.Add(new Label { Text = "Costantino Cerrotta • IC8TEM", Font = W.UiBold, ForeColor = W.C(W.Th.Accent), AutoSize = true, Location = new Point(86, 56) });
        p.Controls.Add(head);
        Label Sec(string t) => new Label { Text = t, Font = W.UiBold, ForeColor = W.C(W.Th.Accent), AutoSize = true, Margin = new Padding(3, 10, 3, 3) };
        Control Link(string t, string url)
        {
            if (url == "") return new Label { Text = t, AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(3, 1, 3, 1) };
            var l = new LinkLabel { Text = t, AutoSize = true, MaximumSize = new Size(560, 0), LinkColor = W.C(W.Th.Accent), Margin = new Padding(3, 1, 3, 1) };
            l.LinkClicked += (_, _) => W.Open(url);
            return l;
        }
        p.Controls.Add(Sec("Contatti"));
        p.Controls.Add(Link("ccerrotta@gmail.com", "mailto:ccerrotta@gmail.com"));
        p.Controls.Add(Link("ic8tem@gmail.com", "mailto:ic8tem@gmail.com"));
        p.Controls.Add(Link("www.qrz.com/db/ic8tem", "https://www.qrz.com/db/ic8tem"));
        p.Controls.Add(Link("Sostieni il progetto: ko-fi.com/ic8tem", "https://ko-fi.com/ic8tem"));
        p.Controls.Add(Sec("Riconoscimenti (credits)"));
        foreach (var c in Credits.List) p.Controls.Add(Link("• " + L.T(c.text), c.url));
        p.Controls.Add(new Label { Text = "I dati restano accanto al programma (YA-PROP.ini, CALL3.TXT, cartella Dati): nulla in AppData. La password LoTW non viene mai salvata.", AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = W.C(W.Th.Muted), Margin = new Padding(3, 10, 3, 3) });
        var close = new Button { Text = "Chiudi", DialogResult = DialogResult.OK, Size = new Size(90, 30), Margin = new Padding(470, 10, 3, 3) };
        p.Controls.Add(close);
        AcceptButton = close;
        Controls.Add(p);
        W.Translate(this);
    }
}

/// <summary>Verifica UDP: impostazioni di WSJT-X, JTDX, MSHV, MadModem, Aurora, N1MM Logger+ e QLog confrontate con quelle di YA-PROP, con la correzione.</summary>
public sealed class UdpCheckForm : Form
{
    readonly AppState _st;
    readonly RichTextBox _box;
    readonly Button _fix;
    List<UdpDoctor.Finding> _res = new List<UdpDoctor.Finding>();

    public UdpCheckForm(AppState st, List<UdpDoctor.Finding> first = null)
    {
        _st = st;
        Text = "YA-PROP — verifica UDP";
        Icon = W.AppIcon();
        Font = W.Ui;
        BackColor = W.C(W.Th.Page);
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 520);
        var t = st.UdpTarget();
        var head = new Label
        {
            Dock = DockStyle.Top, Height = 58, Padding = new Padding(10, 8, 10, 0), ForeColor = W.C(W.Th.Muted),
            Text = L.F("YA-PROP ascolta su {0}:{1}", t.ListenHost, t.ListenPort) + (t.Forward ? L.F(" e ritrasmette a {0}:{1}", t.ForwardHost, t.ForwardPort) : L.T(" (rimbalzo UDP spento)")) +
                   ". " + L.T("\"Correggi\" mette questi valori nei programmi chiusi, dopo averne copiato le impostazioni nella cartella Dati\\copie-impostazioni. I programmi aperti vanno chiusi prima: alla chiusura riscrivono le loro impostazioni."),
        };
        _box = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = W.MakeFont(9.5) };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var close = new Button { Text = "Chiudi", Size = new Size(90, 28) };
        _fix = new Button { Text = "Correggi", Size = new Size(100, 28), BackColor = W.C(W.Th.Accent), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        var again = new Button { Text = "Ricontrolla", Size = new Size(100, 28) };
        bar.Controls.Add(close); bar.Controls.Add(_fix); bar.Controls.Add(again);
        Controls.Add(_box); Controls.Add(head); Controls.Add(bar);
        close.Click += (_, _) => Close();
        again.Click += async (_, _) => await Run();
        _fix.Click += async (_, _) =>
        {
            _fix.Enabled = false;
            var done = await Task.Run(() => UdpDoctor.FixAll(_res));
            await Run(string.Join("\n", done));
        };
        if (first != null) ShowList(first, ""); else Shown += async (_, _) => await Run();
    }

    async Task Run(string extra = "")
    {
        _box.Text = L.T("Controllo in corso…");
        _fix.Enabled = false;
        var r = await Task.Run(() => { try { return _st.CheckUdp(); } catch (Exception ex) { return new List<UdpDoctor.Finding> { new UdpDoctor.Finding { Program = "Verifica", Text = ex.Message } }; } });
        ShowList(r, extra);
    }

    void ShowList(List<UdpDoctor.Finding> r, string extra)
    {
        _res = r;
        _box.Clear();
        foreach (var f in r)
        {
            _box.SelectionFont = W.MakeFont(10, FontStyle.Bold);
            _box.SelectionColor = f.Ok ? Color.FromArgb(46, 125, 50) : Color.Firebrick;
            _box.AppendText((f.Ok ? "✔  " : "✘  ") + f.Program + (f.Running ? "  (" + L.T("aperto") + ")" : "") + "\n");
            _box.SelectionFont = W.MakeFont(9.5);
            _box.SelectionColor = Color.Black;
            _box.AppendText("     " + f.Text + "\n");
            if (f.File != "") { _box.SelectionColor = Color.Gray; _box.SelectionFont = W.MakeFont(8.5); _box.AppendText("     " + f.File + "\n"); }
            _box.AppendText("\n");
        }
        if (extra != "") { _box.SelectionColor = Color.Black; _box.SelectionFont = W.MakeFont(9.5, FontStyle.Bold); _box.AppendText(extra + "\n"); }
        _fix.Enabled = r.Any(x => x.Fix != null);
    }
}

/// <summary>Tabella della previsione di propagazione (PropRenderer), con suggerimenti al passaggio del mouse.</summary>
public sealed class PropPanel : Control
{
    /// <summary>Che cosa si disegna: la tabella della previsione, l'attività FT8 o le mappe per banda.</summary>
    public IPageRenderer Page = new PropRenderer();
    public AppState State;
    public Theme Theme = Theme.Get("chiaro");
    readonly ToolTip _tip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 20000 };
    string _hover = "";

    public PropPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (State == null) return;
        try { Page.Draw(new GdiCanvas(e.Graphics), State, Theme, ClientSize.Width, ClientSize.Height); }
        catch (Exception ex) { ErrorLog.Write("disegno della previsione", ex); }
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (Page is HeardRenderer) Focus(); }   // la rotella va al controllo con il fuoco

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Page.Wheel(e.Delta > 0 ? 1 : -1); Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        for (int i = Page.Hits.Count - 1; i >= 0; i--)
            if (Page.Hits[i].Click != null && Page.Hits[i].Contains(e.X, e.Y))
            {
                _hover = ""; _tip.Hide(this);   // il clic può cambiare linguetta: il suggerimento non deve restare
                Page.Hits[i].Click(); Invalidate(); return;
            }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string text = "";
        for (int i = Page.Hits.Count - 1; i >= 0; i--)
            if (Page.Hits[i].Contains(e.X, e.Y)) { text = Page.Hits[i].Text; break; }
        if (text == _hover) return;
        _hover = text;
        if (text.Length > 0) _tip.Show(text, this, e.X + 14, e.Y + 18, 20000); else _tip.Hide(this);
    }
}

/// <summary>Linguetta "Propagazione (sperimentale)" della versione Windows 7.</summary>
public sealed class PropPage : Panel
{
    readonly AppState _st;
    readonly PropPanel _table;
    readonly Label _ant, _msg, _warn;
    /// <summary>Station = l'essenziale, nel fascione; More e Calc = il resto, nelle linguette «Stazione» e «Previsione» delle Impostazioni.</summary>
    public readonly List<Control> Station = new List<Control>(), More = new List<Control>(), Calc = new List<Control>();
    readonly TextBox _height;
    readonly Action _fillModels;
    /// <summary>La finestra che sta davanti: quella delle Impostazioni, se è aperta (More sta lì), altrimenti la principale.</summary>
    Form Front => More[0].FindForm() ?? FindForm();
    readonly Timer _timer = new Timer { Interval = 2000 };
    readonly ToolTip _tips = new ToolTip();
    public bool Active;

    static double Num(string s, double def) =>
        double.TryParse((s ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : def;

    static string F(double v, string fmt) => v.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);

    public PropPage(AppState st, Theme th)
    {
        _st = st;
        var p = st.Prop;
        _table = new PropPanel { State = st, Theme = th, Dock = DockStyle.Fill };
        void Changed() { st.StationEdited(); _table.Invalidate(); }
        TextBox Box(string text, int w, Action<string> set, string tip = null, bool live = false)
        {
            var b = new TextBox { Text = text, Width = w, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
            b.Leave += (_, _) => set(b.Text);
            b.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { set(b.Text); e.SuppressKeyPress = true; } };
            if (tip != null) { if (live) W.LiveTip(b, L.T(tip)); else _tips.SetToolTip(b, L.T(tip)); }
            return b;
        }

        FlowLayoutPanel Row(params Control[] cs) => W.Row(cs);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = W.C(W.Th.Bar), Padding = new Padding(4, 2, 4, 2) };
        bar.Controls.Add(W.Label("Verso"));
        var destErr = W.Label("", true, 0xFFB22222);
        destErr.Visible = false;
        var dest = Box(st.DestName, 120, v =>
        {
            v = (v ?? "").Trim();
            string err = "";
            if (!string.Equals(v, st.DestName, StringComparison.OrdinalIgnoreCase)) st.SetDestText(v, out err);
            destErr.Text = err; destErr.Visible = err != "";
            _table.Invalidate();
        }, "Locatore o nominativo della destinazione; si può anche cliccare un punto della mappa");
        bar.Controls.Add(dest);
        bar.Controls.Add(destErr);
        st.DestChanged += () =>
        {
            Action a = () => { dest.Text = st.DestName; destErr.Text = ""; destErr.Visible = false; };
            try { if (IsHandleCreated) BeginInvoke(a); else a(); } catch { }
        };
        var way = W.Combo(new[] { "Via corta (SP)", "Via lunga (LP)", "SP e LP a confronto" }, p.Compare ? 2 : p.LongPath ? 1 : 0, i => { p.LongPath = i == 1; p.Compare = i == 2; Changed(); }, 150);
        _tips.SetToolTip(way, L.T("Con «SP e LP a confronto» ogni casella mostra la via più favorevole; il triangolino arancio segna quelle in cui conviene la via lunga"));
        bar.Controls.Add(way);
        bar.Controls.Add(W.Combo(new[] { "Io trasmetto", "Io ricevo" }, p.Reverse ? 1 : 0, i => { p.Reverse = i == 1; Changed(); }, 105));
        bar.Controls.Add(W.Button("Ricalcola", () => { st.RequestProp(true); _table.Invalidate(); }, true));
        bar.Controls.Add(W.Button("Esporta per voacapl…", Export));
        _msg = W.Label("", false, W.Th.Muted);
        bar.Controls.Add(_msg);

        TextBox req = null;
        var mode = W.Combo(PropSettings.Modes, p.Mode, i => { if (i == p.Mode) return; p.Mode = i; p.ReqSnr = PropSettings.ModeSnr[i]; if (req != null) req.Text = F(p.ReqSnr, "0.#"); Changed(); }, 60);
        req = Box(F(p.ReqSnr, "0.#"), 40, v => { p.ReqSnr = Num(v, p.ReqSnr); Changed(); }, "SNR in 2500 Hz, come in WSJT-X: FT8 -21, FT4 -17, CW -15, SSB +3", true);
        var power = Box(F(p.PowerW, "0.#"), 50, v => { p.PowerW = Math.Max(0.1, Num(v, p.PowerW)); Changed(); });
        ComboBox model = null; bool fill = false;
        model = W.Combo(YaProp.Core.Prop.AntChoices.List(), YaProp.Core.Prop.AntChoices.Index(p), i =>
        {
            if (fill || !YaProp.Core.Prop.AntChoices.Set(p, i)) return;
            if (p.AntModel == YaProp.Core.Prop.AntModels.File && string.IsNullOrWhiteSpace(p.AntFile)) PickAntenna();
            if (p.AntModel == YaProp.Core.Prop.AntModels.Nec && YaProp.Core.Prop.NecLobes.All.Count == 0) NecDialog();
            ShowAnt(); Changed();
        }, 155);
        model.DropDownWidth = 260;   // i nomi delle antenne di YA-NEC possono essere lunghi
        _fillModels = () => { fill = true; try { W.Refill(model, YaProp.Core.Prop.AntChoices.List(), YaProp.Core.Prop.AntChoices.Index(p)); } finally { fill = false; } };
        _tips.SetToolTip(model, L.T("Antenne pronte calcolate sul suolo scelto (o sul terreno vero), un file d'antenna VOACAP oppure l'isotropa. Le Yagi hanno le correnti delle impedenze mutue; Moxon, quad e delta sono modelli semplificati."));
        Station.Add(Row(W.Label("Antenna"), model));
        var height = _height = Box(F(p.AntHeight, "0.#"), 40, v => { p.AntHeight = Math.Max(0, Math.Min(300, Num(v, p.AntHeight))); Changed(); },
            "Altezza sul suolo: del centro (dipolo, Yagi, Moxon, loop), del vertice (V invertita) o della base (verticali, 0 = a terra con i radiali)");
        Station.Add(Row(W.Label("altezza (m)"), height, W.Label("Modo"), mode));
        Station.Add(Row(W.Label("Potenza (W)"), power));
        More.Add(Row(W.Label("Suolo"), W.Combo(YaProp.Core.Prop.AntModels.GroundNames, p.Ground, i => { p.Ground = i; Changed(); }, 120)));
        More.Add(Row(W.Button("Per banda…", BandDialog), W.Button("File VOACAP…", PickAntenna), W.Button("Lobi di YA-NEC…", NecDialog)));
        // le antenne di VOACAP (itshfbc/antennas di voacapl) già dentro il programma
        var lib = YaProp.Core.Prop.VoaLibrary.All;
        if (lib.Count > 0)
        {
            int sel = 0;
            for (int i = 0; i < lib.Count; i++) if (string.Equals(lib[i].Name, p.VoaLibName, StringComparison.OrdinalIgnoreCase)) sel = i + 1;
            var libCombo = W.Combo(new[] { "Antenne di VOACAP…" }.Concat(lib.Select(a => a.ToString())).ToArray(), sel, i =>
            {
                if (i <= 0) return;
                p.VoaLibName = lib[i - 1].Name;
                if (p.AntModel != YaProp.Core.Prop.AntModels.VoaLib) model.SelectedIndex = YaProp.Core.Prop.AntModels.VoaLib;
                else { ShowAnt(); Changed(); }
            }, 210);
            libCombo.DropDownWidth = 420;
            W.LiveTip(libCombo, L.T("Le antenne che vengono con VOACAP (cartelle default e samples di itshfbc/antennas): cortine CCIR, rombiche, log-periodiche, verticali, dipoli, Yagi… calcolate con le routine di voacapl per ogni MHz da 2 a 30"));
            More.Add(libCombo);
        }
        st.StationChanged += () =>
        {
            Action a = () =>
            {
                mode.SelectedIndex = p.Mode; _fillModels();
                req.Text = F(p.ReqSnr, "0.#"); power.Text = F(p.PowerW, "0.#"); height.Text = F(p.AntHeight, "0.#");
                ShowAnt();
            };
            try { if (IsHandleCreated) BeginInvoke(a); else a(); } catch { }
        };
        _ant = W.Label("", false, W.Th.Muted);
        _ant.UseMnemonic = false;
        Station.Add(_ant);
        More.Add(W.Check("Rotativa (punta la stazione)", p.AntRotating, v => { p.AntRotating = v; Changed(); }, "Per le antenne direttive: se spenta, vale la direzione fissa scritta accanto"));
        More.Add(Row(W.Label("direzione fissa (°)"), Box(F(p.AntBearing, "0"), 40, v => { p.AntBearing = ((Num(v, p.AntBearing) % 360) + 360) % 360; Changed(); })));
        More.Add(Row(W.Label("SNR richiesto (dB)"), req));
        More.Add(Row(W.Label("Rumore"), W.Combo(PropSettings.NoiseNames, p.Noise, i => { p.Noise = i; Changed(); }, 105)));
        More.Add(W.Check("Terreno reale (HFTA, Copernicus GLO-30)", p.Terrain, v => { p.Terrain = v; Changed(); },
            "Angoli di partenza dalla posizione vera: il calcolo del terreno di YA-NEC (alla HFTA) sul profilo Copernicus GLO-30 verso la stazione, per tutte le antenne pronte e per i lobi di YA-NEC"));
        More.Add(Row(W.Label("locatore preciso dell'antenna"), Box(p.TerrainLoc, 95, v => { p.TerrainLoc = (v ?? "").Trim(); Changed(); }, "Locatore a 8 o 10 caratteri (es. JN70CN83CL): il profilo del terreno parte da qui; vuoto = il locatore della stazione", true)));
        // con il locatore corto il terreno parte dal centro di un rettangolo di chilometri: si dice (Claude, 22/12/2026)
        _warn = W.Label("⚠ Scrivi il locatore preciso dell'antenna, a 8 o 10 caratteri: con 6 il punto può cadere a chilometri di distanza, anche in mare.", false, 0xFFB45309);
        Station.Add(_warn);
        More.Add(Row(W.Button("Terreno e lobi…", () => ShowTerrain(false)), W.Button("Orizzonte…", () => ShowTerrain(true))));
        Calc.Add(Row(W.Label("SSN"), W.Combo(new[] { "Automatico (eSSN KC2G o GIRO)", "Manuale" }, p.SsnMode == "manual" ? 1 : 0, i => { p.SsnMode = i == 1 ? "manual" : "auto"; Changed(); }, 200),
            Box(F(p.SsnManual, "0"), 40, v => { p.SsnManual = Math.Max(0, Math.Min(300, Num(v, p.SsnManual))); Changed(); }, "SSN manuale (usato anche se gli indici in rete non sono raggiungibili)", true)));
        Calc.Add(W.Check("Correggi con gli spot", p.Nowcast, v => { p.Nowcast = v; Changed(); }, "Confronta la previsione con gli spot dell'ultima ora e corregge le ore vicine all'adesso"));
        ShowAnt();

        Controls.Add(_table);
        Controls.Add(bar);
        W.Translate(this);

        st.PropUpdated += () => { try { BeginInvoke((Action)(() => _table.Invalidate())); } catch { } };
        _timer.Tick += (_, _) => { if (Active) { st.RequestProp(); _table.Invalidate(); } };
        _timer.Start();
    }

    /// <summary>Finestra del terreno: profilo e lobo, oppure l'orizzonte a 360 gradi.</summary>
    public void ShowTerrain(bool horizon) => new TerrainForm(_st, _table.Theme, () => { _st.StationEdited(); _table.Invalidate(); }, horizon).Show(Front);

    public void ShowAnt()
    {
        var t = AntText();
        // lobi di YA-NEC importati, ma non per la banda che si guarda
        if (_st.Prop.AntModel == YaProp.Core.Prop.AntModels.Nec && _st.CoverageBand >= 0 && YaProp.Core.Prop.NecLobes.Of(_st.Prop.NecName).All(n => n.Band != _st.CoverageBand)) t += (t == "" ? "" : " · ") + "⚠ " + _st.Prop.AntText(_st.CoverageBand);
        _ant.Text = t; _ant.Visible = t != "";
        _height.Enabled = !YaProp.Core.Prop.NecText.FixedHeight(_st.Prop);
        _warn.Visible = _st.Prop.Terrain && (_st.Prop.TerrainLoc ?? "").Trim().Length < 8;
    }

    public void SetTheme(Theme th) { _table.Theme = th; _table.Invalidate(); }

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

    /// <summary>Finestra delle antenne per banda: per ogni banda il modello e l'altezza, oppure "come la mia antenna".</summary>
    /// <summary>Apre la finestra senza bloccare (per la prova automatica su GitHub) e la restituisce.</summary>
    public Form TourBandDialog() => BandDialog(false);

    void BandDialog() => BandDialog(true);

    Form BandDialog(bool modal)
    {
        var p = _st.Prop;
        int nb = PropTable.BandNames.Length;
        var names = new[] { "come la mia antenna" }.Concat(YaProp.Core.Prop.AntModels.Names).ToArray();
        var f = new Form
        {
            Text = L.T("Antenne per banda"), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = W.C(W.Th.Page),
            Font = W.Ui, Padding = new Padding(10), ShowInTaskbar = false,
        };
        {
            var tl = new TableLayoutPanel { ColumnCount = 6, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var combos = new ComboBox[nb]; var boxes = new TextBox[nb]; var dirs = new ComboBox[nb]; var azs = new TextBox[nb];
            for (int b = 0; b < nb; b++)
            {
                bool own = p.BandOwnModel(b);
                var (m, h) = p.BandAnt(b);
                combos[b] = W.Combo(names, own ? m + 1 : 0, _ => { }, 190);
                boxes[b] = new TextBox { Text = F(h, "0.#"), Width = 50, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
                tl.Controls.Add(W.Label(PropTable.BandNames[b], true), 0, b);
                tl.Controls.Add(combos[b], 1, b);
                tl.Controls.Add(W.Label(L.T("altezza (m)")), 2, b);
                tl.Controls.Add(boxes[b], 3, b);
                // fissa o rotativa, banda per banda (richiesta di IK6BFH, 30/12/2026); la casella dei gradi serve solo alla fissa
                var az = azs[b] = new TextBox { Text = F(p.BandDir(b).Bearing, "0"), Width = 46, Font = W.Ui, Margin = new Padding(3, 4, 3, 3), Enabled = p.BandDirChoice(b) == 2 };
                _tips.SetToolTip(az, L.T("Direzione fissa dell'antenna, in gradi da nord"));
                dirs[b] = W.Combo(new[] { "direzione: come la mia", "rotativa", "fissa, gradi:" }, p.BandDirChoice(b), i => az.Enabled = i == 2, 190);
                tl.Controls.Add(dirs[b], 4, b); tl.Controls.Add(az, 5, b);
            }
            var note = new Label
            {
                Text = L.T("Ogni antenna si considera accordata sulla sua banda. Il file VOACAP è quello scelto con \"File VOACAP…\"; il suolo e il terreno reale valgono per tutte."),
                AutoSize = true, MaximumSize = new Size(Math.Max(380, tl.PreferredSize.Width), 0), Font = W.Ui, ForeColor = W.C(W.Th.Muted), Padding = new Padding(0, 0, 0, 6),
            };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Padding = new Padding(0, 6, 0, 0) };
            buttons.Controls.Add(W.Button("OK", () =>
            {
                for (int b = 0; b < nb; b++)
                {
                    int sel = combos[b].SelectedIndex;
                    double h = Math.Max(0, Math.Min(300, Num(boxes[b].Text, p.AntHeight)));
                    p.BandAnts[b] = PropSettings.BandText(sel <= 0 ? -1 : sel - 1, h, dirs[b].SelectedIndex, Num(azs[b].Text, p.AntBearing));
                }
                f.DialogResult = DialogResult.OK;
            }, true));
            buttons.Controls.Add(W.Button(L.T("Annulla"), () => f.DialogResult = DialogResult.Cancel));
            buttons.Controls.Add(W.Button(L.T("Tutte come la mia antenna"), () => { foreach (var c in combos.Concat(dirs)) c.SelectedIndex = 0; }));
            // una colonna sola: con i pannelli ancorati in alto la finestra automatica non ne contava la larghezza e usciva stretta e tagliata
            var col = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(10, 10) };
            col.Controls.Add(note); col.Controls.Add(tl); col.Controls.Add(buttons);
            f.Controls.Add(col);
            if (!modal) { f.Show(Front); return f; }
            if (f.ShowDialog(Front) == DialogResult.OK)
            {
                ShowAnt();
                _st.StationEdited(); _table.Invalidate();
            }
            f.Dispose();
            return null;
        }
    }

    void NecDialog()
    {
        using (var f = new NecForm(() => { _fillModels(); ShowAnt(); _st.StationEdited(); _table.Invalidate(); })) f.ShowDialog(Front);
    }

    void Export()
    {
        var t = _st.PropResult;
        if (t == null || t.Error != "") { MessageBox.Show(this, L.T("Prima scegli una stazione o scrivi un locatore."), "YA-PROP"); return; }
        using (var d = new SaveFileDialog { Title = L.T("Esporta il file d'ingresso per voacapl / VOACAP"), FileName = "voacapx.dat", Filter = "VOACAP (*.dat)|*.dat|*.*|*.*" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(d.FileName, VoacapDeck.Build(t, _st.MyCall));
                var voa = Path.ChangeExtension(d.FileName, ".voa");
                File.WriteAllText(voa, VoacapDeck.BuildVoa(t, _st.MyCall));
                string msg = L.F("Salvati {0} (voacapl: in itshfbc/run, poi voacapl ~/itshfbc) e {1} (VOACAP per Windows).", Path.GetFileName(d.FileName), Path.GetFileName(voa));
                if (t.MyAnt != null)
                {
                    Cursor = Cursors.WaitCursor;
                    try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(d.FileName) ?? "", VoacapDeck.AntFileOut), VoacapDeck.BuildAntFile(t)); }
                    finally { Cursor = Cursors.Default; }
                    msg += " " + L.F("Copia {0} (la mia antenna verso questa stazione, tipo 14) in itshfbc/antennas/user.", VoacapDeck.AntFileOut);
                }
                MessageBox.Show(this, msg, "YA-PROP");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "YA-PROP"); }
        }
    }

    void PickAntenna()
    {
        using (var d = new OpenFileDialog { Title = L.T("File d'antenna VOACAP (tipo 11, 13 o 14)"), Filter = "*.*|*.*" })
        {
            if (d.ShowDialog(Front) != DialogResult.OK) return;
            _st.Prop.AntFile = d.FileName;
            _st.Prop.AntModel = YaProp.Core.Prop.AntModels.File;
            ShowAnt();
            _st.StationEdited();
        }
    }
}
