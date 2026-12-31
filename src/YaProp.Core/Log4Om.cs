// Collegamento diretto a Log4OM 2 (richiesta di IC8TEM, 30/12/2026). Due strade:
//  - config.json di Log4OM dice dove sta il database SQLite del log, letto e mai scritto (anche fuori dalle cartelle solite) e quale porta usa il controllo remoto;
//  - il controllo remoto (UDP, di serie porta 2241) risponde a GetRadioStatus con frequenza e modo della radio. Nel database la frequenza di
//    adesso non c'è: ci sono solo i QSO già registrati.
// Con «Clic su una stazione della mappa» (31/12/2026) gli si manda anche SetTxFrequency, in Hz.
// Formati: documento «Log4OM 2 Remote Control interface v.1.1» di IW3HMH, e il codice di GridTracker (BSD) e FTX-1 Remote, che li usano. Niente codice copiato.
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace YaProp.Core;

public static class Log4Om
{
    public const int DefaultPort = 2241;

    public sealed class Config { public string Database = ""; public int Port = DefaultPort; }

    /// <summary>Le impostazioni di Log4OM su questo computer, o null se non c'è.</summary>
    public static Config Read()
    {
        try
        {
            var roam = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return roam == "" ? null : Read(Path.Combine(roam, "Log4OM2"));
        }
        catch { return null; }
    }

    public static Config Read(string folder)
    {
        try
        {
            // l4ong.status dice la cartella dell'utente, se è stata spostata
            string user = Path.Combine(folder, "user"), status = Path.Combine(folder, "l4ong.status");
            if (File.Exists(status))
            {
                var m = Regex.Match(ReadShared(status), @"^\s*USER\s*=\s*(.+?)\s*$", RegexOptions.Multiline);
                if (m.Success && Directory.Exists(m.Groups[1].Value)) user = m.Groups[1].Value;
            }
            var file = Path.Combine(user, "config.json");
            if (!File.Exists(file)) return null;
            using (var doc = JsonDocument.Parse(ReadShared(file)))
            {
                var root = doc.RootElement;
                if (!root.TryGetProperty("UserConfigs", out var list) || list.ValueKind != JsonValueKind.Array) return null;
                string run = Text(root, "RunningConfigurationId");
                JsonElement? pick = null;
                foreach (var c in list.EnumerateArray())
                {
                    if (c.ValueKind != JsonValueKind.Object) continue;
                    if (pick == null || run != "" && Text(c, "ConfigurationId") == run) pick = c;
                }
                if (pick == null) return null;
                var r = new Config();
                int port = Int(pick.Value, "RemoteControlPort");
                if (port > 0 && port < 65536) r.Port = port;
                // DatabaseType: 1 = SQLite; 2 e 3 sono MySQL e MariaDB, che si leggono con la riga «mysql:»
                if (pick.Value.TryGetProperty("DbConfiguration", out var db) && db.ValueKind == JsonValueKind.Object && Int(db, "DatabaseType") == 1) r.Database = Text(db, "Path");
                return r;
            }
        }
        catch { return null; }
    }

    static string ReadShared(string path)
    {
        using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(s)) return r.ReadToEnd();
    }

    static string Text(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";
    static int Int(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

    /// <summary>La domanda sullo stato della radio.</summary>
    public const string StatusRequest = "<RemoteControlRequest><MessageId>C0FC027F-D09E-49F5-9CA6-33A11E05A053</MessageId><RemoteControlMessage>GetRadioStatus</RemoteControlMessage></RemoteControlRequest>";

    /// <summary>Il comando della frequenza, in Hz. Il documento scrive per errore «SetTxFrequeny»: Log4OM vuole il nome intero.</summary>
    public static string TuneRequest(double hz) => "<RemoteControlRequest><MessageId>C0FC027F-D09E-49F5-9CA6-33A11E05A053</MessageId><RemoteControlMessage>SetTxFrequency</RemoteControlMessage><Frequency>"
        + hz.ToString("0", CultureInfo.InvariantCulture) + "</Frequency></RemoteControlRequest>";

    /// <summary>IsTransmitting di una risposta RadioInfo; null se manca o non si capisce.</summary>
    public static bool? ParseTransmitting(string xml)
    {
        var m = Regex.Match(xml ?? "", @"<IsTransmitting>\s*(true|false)\s*</IsTransmitting>", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase) : (bool?)null;
    }

    /// <summary>Frequenza (Hz) e modo da una risposta RadioInfo; false se è un altro messaggio. La frequenza arriva in decine di Hz, come in N1MM.</summary>
    public static bool ParseStatus(string xml, out double hz, out string mode)
    {
        hz = 0; mode = "";
        if (xml == null || xml.IndexOf("<RadioInfo", StringComparison.OrdinalIgnoreCase) < 0) return false;
        string Tag(string n) { var m = Regex.Match(xml, "<" + n + @">([^<]*)</" + n + ">", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.Trim() : ""; }
        if (double.TryParse(Tag("Freq"), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && f > 0) hz = f * 10;
        mode = Tag("Mode");
        return true;
    }
}
