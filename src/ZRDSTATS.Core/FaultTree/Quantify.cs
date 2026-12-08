namespace ZRDSTATS.FaultTree;

public sealed record CutSetResult(IReadOnlyList<string> Events, double P);

/// <param name="FussellVesely">Share of top risk involving this event: (P(top) - P(top | event never happens)) / P(top).</param>
/// <param name="Birnbaum">P(top | event certain) - P(top | event never happens).</param>
/// <param name="Raw">Risk achievement worth: P(top | event certain) / P(top).</param>
/// <param name="Rrw">Risk reduction worth: P(top) / P(top | event never happens). Infinity if removing it eliminates the risk.</param>
public sealed record ImportanceResult(string Event, double P, double FussellVesely, double Birnbaum, double Raw, double Rrw);

public sealed record FaultTreeResult(
    string Top,
    double RareEvent,
    double Mcub,
    double Exact,
    IReadOnlyList<CutSetResult> CutSets,
    IReadOnlyList<ImportanceResult> Importance,
    bool Truncated,
    IReadOnlyList<string> Warnings);

/// <summary>Runs the whole analysis: cut sets, three probability estimates, importance measures.</summary>
public static class Quantify
{
    public static FaultTreeResult Run(FaultTreeModel model, int maxOrder = int.MaxValue)
    {
        double[] p = model.Events.Select(e => e.P).ToArray();
        var cuts = CutSets.Minimal(model, maxOrder);

        var cutResults = cuts
            .Select(c => new CutSetResult(
                c.Select(i => model.Events[i].Name).ToList(),
                c.Aggregate(1.0, (acc, i) => acc * p[i])))
            .OrderByDescending(c => c.P)
            .ToList();

        // Rare-event approximation: sum of cut set probabilities (conservative).
        double rare = cutResults.Sum(c => c.P);
        // Min-cut upper bound: 1 - product of (1 - cut set probability).
        double mcub = 1 - cutResults.Aggregate(1.0, (acc, c) => acc * (1 - c.P));
        // Exact: BDD built from the cut sets.
        var (bdd, root) = Bdd.FromCutSets(cuts);
        double exact = bdd.Probability(root, p);

        var importance = new List<ImportanceResult>();
        foreach (int i in cuts.SelectMany(c => c).Distinct())
        {
            double[] q = (double[])p.Clone();
            q[i] = 1;
            double pIf1 = bdd.Probability(root, q);
            q[i] = 0;
            double pIf0 = bdd.Probability(root, q);

            importance.Add(new ImportanceResult(
                model.Events[i].Name,
                p[i],
                FussellVesely: exact > 0 ? (exact - pIf0) / exact : 0,
                Birnbaum: pIf1 - pIf0,
                Raw: exact > 0 ? pIf1 / exact : 0,
                Rrw: pIf0 > 0 ? exact / pIf0 : double.PositiveInfinity));
        }
        importance.Sort((a, b) => b.FussellVesely.CompareTo(a.FussellVesely));

        return new FaultTreeResult(model.Top, rare, mcub, exact, cutResults, importance,
            Truncated: maxOrder != int.MaxValue, model.Warnings);
    }
}
