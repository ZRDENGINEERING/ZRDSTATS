using System.Globalization;
using System.Text;

namespace ZRDSTATS.FaultTree;

/// <summary>Formats a <see cref="FaultTreeResult"/> as a text report and CSV tables.</summary>
public static class Report
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Probabilities: fixed decimals down to 1e-4, scientific below that.</summary>
    public static string Prob(double x) =>
        x == 0 ? "0" : x >= 1e-4 ? x.ToString("0.00000", Inv) : x.ToString("0.000E+0", Inv);

    static string Num(double x) =>
        double.IsPositiveInfinity(x) ? "inf" : x.ToString("0.000", Inv);

    public static string Text(FaultTreeResult r, string source, string version)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"ZRDSTATS {version}  fault tree  {source}");
        sb.AppendLine();
        sb.AppendLine($"Top event: {r.Top}");
        sb.AppendLine($"P(top)  rare-event {Prob(r.RareEvent)}   MCUB {Prob(r.Mcub)}   exact {Prob(r.Exact)}");
        if (r.Truncated) sb.AppendLine("NOTE: cut sets truncated by --max-order; all values are approximate.");
        sb.AppendLine();

        sb.AppendLine($"Minimal cut sets ({r.CutSets.Count})");
        int width = r.CutSets.Count == 0 ? 10 : Math.Max(10, r.CutSets.Max(c => string.Join(" * ", c.Events).Length));
        for (int i = 0; i < r.CutSets.Count; i++)
        {
            var c = r.CutSets[i];
            sb.AppendLine($"  {i + 1,3}  {string.Join(" * ", c.Events).PadRight(width)}  {Prob(c.P)}");
        }
        sb.AppendLine();

        int nameW = r.Importance.Count == 0 ? 10 : Math.Max(10, r.Importance.Max(x => x.Event.Length));
        sb.AppendLine($"Importance  {"".PadRight(nameW - 10)}       P        F-V   Birnbaum      RAW      RRW");
        foreach (var x in r.Importance)
            sb.AppendLine($"  {x.Event.PadRight(nameW)}  {Prob(x.P),9}  {Num(x.FussellVesely),7}  {Prob(x.Birnbaum),9}  {Num(x.Raw),7}  {Num(x.Rrw),7}");

        if (r.Warnings.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Warnings");
            foreach (string w in r.Warnings) sb.AppendLine($"  {w}");
        }
        return sb.ToString();
    }

    /// <summary>Writes &lt;name&gt;_cutsets.csv and &lt;name&gt;_importance.csv; returns the paths.</summary>
    public static string[] WriteCsv(FaultTreeResult r, string folder, string name)
    {
        Directory.CreateDirectory(folder);
        string cutPath = Path.Combine(folder, $"{name}_cutsets.csv");
        string impPath = Path.Combine(folder, $"{name}_importance.csv");

        var cut = new StringBuilder("rank,order,p,events\n");
        for (int i = 0; i < r.CutSets.Count; i++)
        {
            var c = r.CutSets[i];
            cut.Append(Inv, $"{i + 1},{c.Events.Count},{c.P:R},\"{string.Join(" * ", c.Events)}\"\n");
        }
        File.WriteAllText(cutPath, cut.ToString());

        var imp = new StringBuilder("event,p,fussell_vesely,birnbaum,raw,rrw\n");
        foreach (var x in r.Importance)
            imp.Append(Inv, $"{x.Event},{x.P:R},{x.FussellVesely:R},{x.Birnbaum:R},{x.Raw:R},{(double.IsPositiveInfinity(x.Rrw) ? "inf" : x.Rrw.ToString("R", Inv))}\n");
        File.WriteAllText(impPath, imp.ToString());

        return [cutPath, impPath];
    }
}
