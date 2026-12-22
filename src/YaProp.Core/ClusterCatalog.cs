// I cluster ricontrollati per YA-CONTEST (Assets/cluster.csv, 58 nodi), DXMAPS e due indirizzi scritti dall'utente.
using System.Text;

namespace YaProp.Core;

public sealed class ClusterNode
{
    /// <summary>Identificativo salvato nelle impostazioni: host:porta, oppure "own1" / "own2".</summary>
    public string Id = "";
    public string Name = "", Host = "", Software = "", Skimmer = "", Zone = "", Note = "", Extra = "";
    public int Port;
    public string Address => Host == "" ? "" : Host + ":" + Port;
    public bool IsRbn => Host.Equals("telnet.reversebeacon.net", StringComparison.OrdinalIgnoreCase);
    public string Title => (Zone == "" ? "" : Zone + " · ") + Name + (Skimmer == "" || Skimmer == "no" ? "" : " · " + Skimmer.ToUpperInvariant());

    /// <summary>
    /// Comandi dopo il collegamento per accendere o spegnere gli spot automatici, secondo il programma del nodo (docs/CLUSTER.md).
    /// Per gli indirizzi propri valgono solo quelli scritti dall'utente.
    /// </summary>
    public string Commands(bool skimmer)
    {
        if (Id.StartsWith("own")) return Extra;
        if (Software.StartsWith("DX Spider")) return skimmer ? "set/skimmer" : "unset/skimmer";
        if (Software.StartsWith("CC Cluster")) return skimmer ? "set/skimmer;set/ft8;set/ft4" : "set/noskimmer;set/noft8;set/noft4";
        if (Software.StartsWith("AR-Cluster")) return skimmer ? "set dx filter" : "set dx filter not skimmer";
        if (Software == "DXMAPS") return skimmer ? "set/skimmer" : "set/noskimmer";
        return "";   // RBN e Skimmer Server: solo spot automatici, niente comandi
    }
}

public static class ClusterCatalog
{
    public static readonly ClusterNode Dxmaps = new ClusterNode { Id = "dxmaps.com:7300", Name = "DXMAPS (EA6VQ)", Host = "dxmaps.com", Port = 7300, Software = "DXMAPS", Skimmer = "cw+rtty+ft8", Zone = "WW" };
    static List<ClusterNode> _list;

    public static List<ClusterNode> List
    {
        get
        {
            if (_list != null) return _list;
            var l = new List<ClusterNode> { Dxmaps };
            try
            {
                using (var s = typeof(ClusterCatalog).Assembly.GetManifestResourceStream("YaProp.Assets.cluster.csv"))
                using (var r = new StreamReader(s, Encoding.UTF8))
                    l.AddRange(Parse(r.ReadToEnd()));
            }
            catch (Exception ex) { ErrorLog.Write("elenco dei cluster", ex); }
            return _list = l;
        }
    }

    public static List<ClusterNode> Parse(string csv)
    {
        var l = new List<ClusterNode>();
        foreach (var line in (csv ?? "").Split('\n').Select(x => x.Trim()).Where(x => x != "" && x[0] != '#' && !x.StartsWith("nome;")))
        {
            var p = line.Split(new[] { ';' }, 6);
            if (p.Length < 5 || !SplitAddress(p[1], out var h, out var port)) continue;
            l.Add(new ClusterNode { Id = p[1].Trim(), Name = p[0].Trim(), Host = h, Port = port, Software = p[2].Trim(), Skimmer = p[3].Trim(), Zone = p[4].Trim(), Note = p.Length > 5 ? p[5].Trim() : "" });
        }
        return l;
    }

    /// <summary>"host:porta" (senza porta vale 7300).</summary>
    public static bool SplitAddress(string s, out string host, out int port)
    {
        s = (s ?? "").Trim(); host = s; port = 7300;
        int i = s.LastIndexOf(':');
        if (i >= 0) { host = s.Substring(0, i).Trim(); if (!int.TryParse(s.Substring(i + 1).Trim(), out port)) return false; }
        return host.Length > 2 && host.IndexOfAny(new[] { ' ', '/', ';', '|', ':' }) < 0 && port > 0 && port <= 65535;
    }
}
