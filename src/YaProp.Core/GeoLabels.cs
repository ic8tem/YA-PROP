// Etichette sulla mappa: paesi DXCC (da cty.dat), call area dei paesi che le hanno (Assets/callarea.csv) e gruppi IOTA.
// L'elenco IOTA (groups.json di iota-world.org) è per uso personale non commerciale: come in YA-CONTEST non è incluso, lo scarica l'utente.
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace YaProp.Core;

public sealed class GeoLabel { public string Text = "", Name = "", Entity = ""; public LatLon Pos; }

/// <summary>Gruppo IOTA con il riquadro ufficiale (gradi); il riquadro può passare il 180° meridiano (LonMin maggiore di LonMax).</summary>
public sealed class IotaGroup
{
    public string Ref = "", Name = "";
    public double LatMin, LatMax, LonMin, LonMax;
    public double Width { get { double w = LonMax - LonMin; return w < 0 ? w + 360 : w; } }
    public LatLon Center { get { double lo = LonMin + Width / 2; return new LatLon((LatMin + LatMax) / 2, lo > 180 ? lo - 360 : lo); } }
    public double Area => Math.Max(0.01, LatMax - LatMin) * Math.Max(0.01, Width);
    public bool Contains(LatLon p)
    {
        double d = p.Lon - LonMin; while (d < 0) d += 360; while (d >= 360) d -= 360;
        return p.Lat >= LatMin && p.Lat <= LatMax && d <= Width;
    }
}

public static class CallAreas
{
    static List<GeoLabel> _all;
    public static List<GeoLabel> All
    {
        get
        {
            if (_all != null) return _all;
            var l = new List<GeoLabel>();
            var asm = typeof(CallAreas).Assembly;
            var n = asm.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith("callarea.csv", StringComparison.OrdinalIgnoreCase));
            if (n != null)
                using (var r = new StreamReader(asm.GetManifestResourceStream(n)))
                {
                    string s;
                    while ((s = r.ReadLine()) != null)
                    {
                        var p = s.Split(';');
                        if (s.StartsWith("#") || p.Length < 5 || !double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var la) || !double.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var lo)) continue;
                        l.Add(new GeoLabel { Entity = p[0].Trim(), Text = p[1].Trim(), Name = p[2].Trim(), Pos = new LatLon(la, lo) });
                    }
                }
            return _all = l;
        }
    }
}

public sealed class IotaDb
{
    public const string DownloadPage = "https://www.iota-world.org/islands-on-the-air/downloads.html";
    static readonly Regex RefRx = new Regex(@"^(AF|AN|AS|EU|NA|OC|SA)-?(\d{1,3})$", RegexOptions.Compiled);
    static string FilePath => Path.Combine(Settings.DataDir, "iota", "groups.json");
    static string SurePath => Path.Combine(Settings.DataDir, "iota", "dxcc_matches_one_iota.json");
    /// <summary>Gruppi che comprendono un intero paese DXCC (dxcc_matches_one_iota.json): chi è di quel paese vale di sicuro quel riferimento.</summary>
    public HashSet<string> Sure { get; private set; } = new HashSet<string>();
    /// <summary>I gruppi, dal riquadro più piccolo; vuoto se l'elenco non c'è.</summary>
    public List<IotaGroup> Groups { get; private set; } = new List<IotaGroup>();

    public void Load() { try { if (File.Exists(FilePath)) Groups = Parse(File.ReadAllText(FilePath)); if (File.Exists(SurePath)) Sure = ParseSure(File.ReadAllText(SurePath)); } catch (Exception ex) { ErrorLog.Write("elenco IOTA", ex); } }

    /// <summary>Copia l'elenco scaricato dall'utente fra i dati; restituisce l'errore (vuoto = fatto).</summary>
    public string Import(string path)
    {
        try
        {
            var txt = File.ReadAllText(path);
            var sure = ParseSure(txt);
            if (sure.Count >= 20)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SurePath));
                File.WriteAllText(SurePath, txt); Sure = sure;
                return "";
            }
            var l = Parse(txt);
            if (l.Count < 100) return L.T("Non è l'elenco dei gruppi IOTA: serve il file groups.json di iota-world.org.");
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, txt);
            Groups = l;
            return "";
        }
        catch (JsonException) { return L.T("Non è l'elenco dei gruppi IOTA: serve il file groups.json di iota-world.org."); }
        catch (Exception ex) { return ex.Message; }
    }

    /// <summary>Riferimenti del file "un DXCC, un solo IOTA": righe con dxcc_num e refno, senza riquadri. Vuoto se il file è un altro.</summary>
    static HashSet<string> ParseSure(string json)
    {
        var h = new HashSet<string>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return h;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("refno", out var r) || !e.TryGetProperty("dxcc_num", out _) || e.TryGetProperty("latitude_min", out _)) continue;
                var m = RefRx.Match(r.ToString().Trim().ToUpperInvariant());
                if (m.Success) h.Add(m.Groups[1].Value + "-" + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture).ToString("000"));
            }
        }
        return h;
    }

    /// <summary>"Elenco caricato: 1178 gruppi · 99 valgono per un intero paese DXCC".</summary>
    public string State => (Groups.Count > 0 ? L.F("Elenco caricato: {0} gruppi", Groups.Count) : L.T("Nessun elenco caricato")) + (Sure.Count > 0 ? " · " + L.F("{0} valgono per un intero paese DXCC", Sure.Count) : "");

    /// <summary>"Florida State -Dade County- group" → "Florida State (Dade County) group": nel file i trattini stanno per le parentesi.</summary>
    static string Tidy(string n) => Regex.Replace(Regex.Replace(n.Trim(), @"\s-(?=\S)([^-]+)-(?=\s|$)", " ($1)"), @"\s-(?=\S)([^-]+)$", " ($1)");

    public static List<IotaGroup> Parse(string json)
    {
        string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ToString()) : "";
        double Dbl(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN;
        var l = new List<IotaGroup>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return l;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                var m = RefRx.Match(Str(e, "refno").Trim().ToUpperInvariant());
                if (!m.Success) continue;
                var g = new IotaGroup
                {
                    Ref = m.Groups[1].Value + "-" + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture).ToString("000"), Name = Tidy(Str(e, "name")),
                    LatMin = Dbl(Str(e, "latitude_min")), LatMax = Dbl(Str(e, "latitude_max")), LonMin = Dbl(Str(e, "longitude_min")), LonMax = Dbl(Str(e, "longitude_max")),
                };
                if (double.IsNaN(g.LatMin + g.LatMax + g.LonMin + g.LonMax)) continue;
                if (g.LatMin > g.LatMax) { var t = g.LatMin; g.LatMin = g.LatMax; g.LatMax = t; }
                // nel file "min" e "max" sono in valore assoluto: a ovest e a sud risultano scambiati. Il riquadro è sempre quello stretto,
                // e passa il 180° solo se i due estremi distano più di mezzo giro (AS-027, OC-016…); AN-016 (Antartide) fa il giro intero
                double a = Math.Min(g.LonMin, g.LonMax), z = Math.Max(g.LonMin, g.LonMax);
                bool cross = z - a > 180 && z - a < 359.9;
                g.LonMin = cross ? z : a; g.LonMax = cross ? a : z;
                l.Add(g);
            }
        }
        return l.OrderBy(g => g.Area).ToList();
    }

    /// <summary>
    /// Gruppi che possono comprendere il punto, al massimo tre, dal riquadro più piccolo. È un tentativo: il riquadro contiene anche
    /// mare e terraferma, quindi non dice che lì c'è un'isola valida.
    /// </summary>
    public List<IotaGroup> At(LatLon p) => Groups.Where(g => g.Contains(p)).Take(3).ToList();
}
