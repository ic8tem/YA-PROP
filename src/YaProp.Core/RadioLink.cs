// Banda e modo dalla radio (richiesta di IK6BFH, 30/12/2026): dal programma digitale via UDP (NBMODES, WSJT-X, JTDX, MSHV), da OmniRig
// (Windows), da Log4OM (vedi Log4Om.cs) o da rigctld di Hamlib. Si legge soltanto: YA-PROP non comanda mai la radio.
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

    CancellationTokenSource _cts;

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
    }

    void State(bool ok, string err)
    {
        bool change = ok != Connected || err != Error;
        Connected = ok; Error = err;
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

    void Got(double hz, string mode) { LastData = DateTime.UtcNow; State(true, ""); if (hz > 0) Read?.Invoke(hz, mode); }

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
                while (!ct.IsCancellationRequested)
                {
                    Ask("f", 1, out var f); Ask("m", 2, out var m);
                    Got(ParseHz(f), m.StartsWith("RPRT", StringComparison.Ordinal) ? "" : m.Trim());
                    if (ct.WaitHandle.WaitOne(1500)) return;
                }
            }
        }
    }

    public static double ParseHz(string s) => double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : 0;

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
                    if (Log4Om.ParseStatus(xml, out var hz, out var mode) && hz > 0) Got(hz, mode);
                    else State(false, L.T("Log4OM risponde, ma non ha una radio collegata"));
                }
                catch (SocketException) { }   // nessuno in ascolto, o risposta in ritardo
                if (!answered && ++missed >= 2) State(false, L.F("Log4OM non risponde su {0}:{1}", L4Host, port));
                if (ct.WaitHandle.WaitOne(1500)) return;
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
                }
                else State(false, Convert.ToString(Get(rig, "StatusStr"), CultureInfo.InvariantCulture));
                if (ct.WaitHandle.WaitOne(1500)) return;
            }
        }
        finally
        {
            foreach (var o in new[] { rig, app }) if (o != null) try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(o); } catch { }
        }
#pragma warning restore CA1416
    }

    static object Get(object o, string name) => o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null, CultureInfo.InvariantCulture);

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
