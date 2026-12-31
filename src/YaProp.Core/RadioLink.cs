// Banda e modo dalla radio (richiesta di IK6BFH, 30/12/2026): dal programma digitale via UDP (NBMODES, WSJT-X, JTDX, MSHV), da OmniRig
// (Windows), da Log4OM (vedi Log4Om.cs) o da rigctld di Hamlib. Di serie si legge soltanto. Se l'utente accende
// «Clic su una stazione della mappa: sintonizza la radio» (altra richiesta di IK6BFH, 31/12/2026) si manda la frequenza, e nient'altro: mai
// mentre la radio trasmette, e mai se non dice se sta trasmettendo.
using System.Globalization;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

namespace YaProp.Core;

/// <summary>Lettura periodica di frequenza e modo da OmniRig o da rigctld, in un thread suo.</summary>
public sealed class RadioLink
{
    public const string Udp = "udp", OmniRig = "omnirig", Rigctld = "rigctld", Log4OmUdp = "log4om";
    public static readonly string[] Sources = { Udp, Log4OmUdp, OmniRig, Rigctld };
    public static readonly string[] SourceNames = { "NBMODES, WSJT-X, JTDX, MSHV (UDP)", "Log4OM 2", "OmniRig (Windows)", "rigctld (Hamlib)" };

    public string Host = "127.0.0.1";
    public int Port = 4532;
    /// <summary>Log4OM: indirizzo e porta del controllo remoto; porta 0 = quella scritta nelle sue impostazioni.</summary>
    public string L4Host = "127.0.0.1";
    public int L4Port;
    public int L4PortNow => L4Port > 0 ? L4Port : Log4Om.Read()?.Port ?? Log4Om.DefaultPort;
    /// <summary>Radio di OmniRig: 1 o 2.</summary>
    public int Rig = 1;
    public string Source { get; private set; } = Udp;
    public bool Running => _cts != null;
    public bool Connected { get; private set; }
    public string Error { get; private set; } = "";
    public DateTime LastData { get; private set; }
    /// <summary>Frequenza (Hz) e modo come li dice la radio.</summary>
    public event Action<double, string> Read;
    public event Action StateChanged;
    /// <summary>Esito di Tune: gli Hz chiesti e l'errore ("" = la radio ha riletto quella frequenza).</summary>
    public event Action<double, string> TuneDone;

    CancellationTokenSource _cts;

    // ---------------- comando della frequenza: lo esegue il thread che legge la radio, fra una lettura e l'altra
    readonly object _tuneLock = new object();
    readonly AutoResetEvent _kick = new AutoResetEvent(false);
    double _want, _sent; DateTime _tuneAt;

    /// <summary>Porta la radio su una frequenza; l'esito arriva con TuneDone. Un comando non eseguito subito si butta, non resta in attesa.</summary>
    public void Tune(double hz)
    {
        if (!Running || !Connected) { TuneDone?.Invoke(hz, Error != "" ? Error : L.T("radio non collegata")); return; }
        lock (_tuneLock) { _want = hz; _sent = 0; _tuneAt = DateTime.UtcNow; }
        _kick.Set();
    }

    /// <summary>Da chiamare appena letta la radio: se c'è un comando, controlla la trasmissione (null = la radio non lo dice) e lo manda.</summary>
    void RunTune(Func<bool?> transmitting, Action<double> set)
    {
        double hz;
        lock (_tuneLock) { hz = _want; _want = 0; }
        if (hz <= 0) return;
        var tx = transmitting();
        if (tx != false) { TuneDone?.Invoke(hz, tx == true ? TxText : L.T("la radio non dice se sta trasmettendo: per sicurezza la frequenza non cambia")); return; }
        set(hz);
        lock (_tuneLock) if (_want <= 0) { _sent = hz; _tuneAt = DateTime.UtcNow; }
        _kick.Set();   // si rilegge subito
    }
    public static string TxText => L.T("la radio sta trasmettendo: la frequenza non cambia");

    /// <summary>Confronta la frequenza riletta con quella mandata.</summary>
    void CheckTune(double hz)
    {
        double sent; string err;
        lock (_tuneLock)
        {
            if (_sent <= 0) return;
            if (Math.Abs(hz - _sent) <= 100) err = "";
            else if ((DateTime.UtcNow - _tuneAt).TotalSeconds > 4) err = L.T("la radio non ha cambiato frequenza");
            else return;
            sent = _sent; _sent = 0;
        }
        TuneDone?.Invoke(sent, err);
    }

    void DropTune(string err)
    {
        double hz;
        lock (_tuneLock) { hz = _want > 0 ? _want : _sent; _want = _sent = 0; }
        if (hz > 0) TuneDone?.Invoke(hz, err);
    }

    /// <summary>Attesa fra due letture; un comando la interrompe. Vero = fermarsi.</summary>
    bool Pause(CancellationToken ct)
    {
        bool busy; lock (_tuneLock) busy = _sent > 0;
        return WaitHandle.WaitAny(new[] { ct.WaitHandle, _kick }, busy ? 400 : 1500) == 0;
    }

    public void Start(string source)
    {
        Stop();
        Source = source;
        if (source == Udp) return;   // quello arriva da WsjtxUdp
        var cts = _cts = new CancellationTokenSource();
        var t = new Thread(() => Loop(source, cts.Token)) { IsBackground = true, Name = "radio" };
        if (Compat.IsWindows) try { t.SetApartmentState(ApartmentState.STA); } catch { }   // OmniRig è un oggetto COM
        t.Start();
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        _cts = null; Connected = false; Error = "";
        lock (_tuneLock) _want = _sent = 0;
    }

    void State(bool ok, string err)
    {
        bool change = ok != Connected || err != Error;
        Connected = ok; Error = err;
        if (!ok) DropTune(err);
        if (change) StateChanged?.Invoke();
    }

    void Loop(string source, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { if (source == OmniRig) OmniRigSession(ct); else if (source == Log4OmUdp) Log4OmSession(ct); else RigctldSession(ct); }
            catch (Exception ex) { if (!ct.IsCancellationRequested) State(false, (ex is TargetInvocationException || ex is AggregateException ? ex.InnerException ?? ex : ex).Message); }
            ct.WaitHandle.WaitOne(5000);
        }
    }

    void Got(double hz, string mode) { LastData = DateTime.UtcNow; State(true, ""); if (hz > 0) { Read?.Invoke(hz, mode); CheckTune(hz); } }

    // ---------------- rigctld: "f" = frequenza, "m" = modo e larghezza

    void RigctldSession(CancellationToken ct)
    {
        using (var c = new TcpClient())
        {
            if (!c.ConnectAsync(Host, Port).Wait(4000)) throw new Exception(L.F("rigctld non risponde su {0}:{1}", Host, Port));
            c.ReceiveTimeout = c.SendTimeout = 4000;
            using (var s = c.GetStream())
            using (var r = new StreamReader(s, Encoding.ASCII))
            {
                string Ask(string cmd, int lines, out string first)
                {
                    var b = Encoding.ASCII.GetBytes(cmd + "\n"); s.Write(b, 0, b.Length);
                    first = r.ReadLine() ?? throw new IOException(L.T("collegamento chiuso da rigctld"));
                    // in caso d'errore arriva una riga sola, "RPRT -n"
                    if (!first.StartsWith("RPRT", StringComparison.Ordinal)) for (int i = 1; i < lines; i++) r.ReadLine();
                    return first;
                }
                // Hamlib tiene a memoria il PTT per mezzo secondo e, dopo aver risposto «non lo so», può dire «0» dalla memoria: si crede solo a due
                // «riceve» più distanti di così (visto con rigctld 4.5.5)
                bool? Ptt()
                {
                    var p = ParsePtt(Ask("t", 1, out _));
                    if (p != false) return p;
                    return ct.WaitHandle.WaitOne(650) ? null : ParsePtt(Ask("t", 1, out _));
                }
                while (!ct.IsCancellationRequested)
                {
                    Ask("f", 1, out var f); Ask("m", 2, out var m);
                    Got(ParseHz(f), m.StartsWith("RPRT", StringComparison.Ordinal) ? "" : m.Trim());
                    RunTune(Ptt, hz => Ask("F " + hz.ToString("0", CultureInfo.InvariantCulture), 1, out _));
                    if (Pause(ct)) return;
                }
            }
        }
    }

    public static double ParseHz(string s) => double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : 0;

    /// <summary>PTT di rigctld: 0 = riceve, 1-3 = trasmette; un errore ("RPRT -11") = non si sa.</summary>
    public static bool? ParsePtt(string s) => int.TryParse((s ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v != 0 : (bool?)null;

    // ---------------- Log4OM: una domanda ogni secondo e mezzo; la risposta torna alla porta da cui è partita, quindi non se ne occupa nessuna

    void Log4OmSession(CancellationToken ct)
    {
        int port = L4PortNow, missed = 0;
        var ask = Encoding.UTF8.GetBytes(Log4Om.StatusRequest);
        using (var u = new UdpClient())
        {
            u.Connect(L4Host, port);
            u.Client.ReceiveTimeout = 1200;
            while (!ct.IsCancellationRequested)
            {
                bool answered = false;
                try
                {
                    while (u.Available > 0) { System.Net.IPEndPoint old = null; u.Receive(ref old); }   // risposte arrivate in ritardo
                    u.Send(ask, ask.Length);
                    System.Net.IPEndPoint from = null;
                    var xml = Encoding.UTF8.GetString(u.Receive(ref from));
                    answered = true; missed = 0;
                    if (Log4Om.ParseStatus(xml, out var hz, out var mode) && hz > 0)
                    {
                        Got(hz, mode);
                        RunTune(() => Log4Om.ParseTransmitting(xml), f =>
                        {
                            var b = Encoding.UTF8.GetBytes(Log4Om.TuneRequest(f)); u.Send(b, b.Length);
                            try { u.Receive(ref from); } catch (SocketException) { }   // la sua conferma: fa fede la frequenza riletta
                        });
                    }
                    else State(false, L.T("Log4OM risponde, ma non ha una radio collegata"));
                }
                catch (SocketException) { }   // nessuno in ascolto, o risposta in ritardo
                if (!answered && ++missed >= 2) State(false, L.F("Log4OM non risponde su {0}:{1}", L4Host, port));
                if (Pause(ct)) return;
            }
        }
    }

    // ---------------- OmniRig: proprietà COM lette per nome, senza librerie in più

    void OmniRigSession(CancellationToken ct)
    {
        if (!Compat.IsWindows) throw new Exception(L.T("OmniRig c'è solo in Windows"));
#pragma warning disable CA1416
        var t = Type.GetTypeFromProgID("OmniRig.OmniRigX") ?? throw new Exception(L.T("OmniRig non è installato"));
        object app = Activator.CreateInstance(t), rig = null;
        try
        {
            rig = Get(app, "Rig" + (Rig == 2 ? 2 : 1));
            while (!ct.IsCancellationRequested)
            {
                int st = Convert.ToInt32(Get(rig, "Status"), CultureInfo.InvariantCulture);
                if (st == 4)   // ST_ONLINE
                {
                    double hz = Convert.ToDouble(Get(rig, "Freq"), CultureInfo.InvariantCulture);
                    if (hz <= 0) hz = Convert.ToDouble(Get(rig, "FreqA"), CultureInfo.InvariantCulture);
                    Got(hz, OmniMode(Convert.ToInt32(Get(rig, "Mode"), CultureInfo.InvariantCulture)));
                    RunTune(() => OmniTx(Convert.ToInt32(Get(rig, "Tx"), CultureInfo.InvariantCulture)), f =>
                    {
                        // si scrive il VFO in uso; i file di alcune radio accettano solo FreqA e FreqB
                        int can = Convert.ToInt32(Get(rig, "WriteableParams"), CultureInfo.InvariantCulture), vfo = Convert.ToInt32(Get(rig, "Vfo"), CultureInfo.InvariantCulture);
                        Set(rig, OmniFreq(can, vfo), (int)Math.Round(f));
                    });
                }
                else State(false, Convert.ToString(Get(rig, "StatusStr"), CultureInfo.InvariantCulture));
                if (Pause(ct)) return;
            }
        }
        finally
        {
            foreach (var o in new[] { rig, app }) if (o != null) try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(o); } catch { }
        }
#pragma warning restore CA1416
    }

    static object Get(object o, string name) => o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null, CultureInfo.InvariantCulture);
    static void Set(object o, string name, object v) => o.GetType().InvokeMember(name, BindingFlags.SetProperty, null, o, new[] { v }, CultureInfo.InvariantCulture);

    /// <summary>Stato di OmniRig: PM_RX = riceve, PM_TX = trasmette; altro = il file della radio non lo legge.</summary>
    public static bool? OmniTx(int p) => p == 0x00400000 ? true : p == 0x00200000 ? false : (bool?)null;
    /// <summary>Proprietà di OmniRig su cui scrivere: Freq se si può (PM_FREQ), se no FreqB col VFO B in ricezione, se no FreqA.</summary>
    public static string OmniFreq(int writeable, int vfo) => (writeable & 0x2) != 0 ? "Freq" : (writeable & 0x8) != 0 && (vfo & (0x200 | 0x400 | 0x1000)) != 0 ? "FreqB" : "FreqA";

    /// <summary>Modo di OmniRig (costanti PM_ della sua libreria dei tipi).</summary>
    public static string OmniMode(int m) =>
        (m & 0x01800000) != 0 ? "CW" : (m & 0x06000000) != 0 ? "SSB" : (m & 0x18000000) != 0 ? "DIG" : (m & 0x20000000) != 0 ? "AM" : (m & 0x40000000) != 0 ? "FM" : "";

    /// <summary>
    /// Modo della previsione (indice di PropSettings.Modes) per il modo detto dalla radio; -1 = non si cambia niente. Con un modo dati la radio
    /// non dice se è FT8 o FT4: si resta su quello scelto, o si passa a FT8.
    /// </summary>
    public static int ModeIndex(string mode, int current)
    {
        var m = (mode ?? "").Trim().ToUpperInvariant();
        if (m == "FT8") return 0;
        if (m == "FT4") return 1;
        if (m == "CW" || m == "CWR" || m == "CW-R" || m == "CWN") return 2;
        if (m == "SSB" || m == "USB" || m == "LSB") return 3;
        if (m.StartsWith("DIG", StringComparison.Ordinal) || m.StartsWith("PKT", StringComparison.Ordinal) || m.StartsWith("DATA", StringComparison.Ordinal)) return current <= 1 ? -1 : 0;
        return -1;
    }
}
