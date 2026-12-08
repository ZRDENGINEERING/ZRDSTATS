namespace ZRDSTATS.FaultTree;

/// <summary>
/// Reduced ordered binary decision diagram over basic-event indices (lower index sits higher).
/// Gives the exact top-event probability, including events shared between cut sets.
/// Node 0 is false, node 1 is true.
/// </summary>
public sealed class Bdd
{
    public const int False = 0, True = 1;
    const int TerminalVar = int.MaxValue;
    const int OpAnd = 0, OpOr = 1;

    readonly List<(int Var, int Hi, int Lo)> nodes = [(TerminalVar, False, False), (TerminalVar, True, True)];
    readonly Dictionary<(int, int, int), int> unique = new();
    readonly Dictionary<(int, int, int), int> applyMemo = new();

    public int NodeCount => nodes.Count;

    /// <summary>Diagram for a single event: true when the event occurs.</summary>
    public int Var(int v) => Make(v, True, False);

    public int And(int a, int b) => Apply(OpAnd, a, b);
    public int Or(int a, int b) => Apply(OpOr, a, b);

    int Make(int v, int hi, int lo)
    {
        if (hi == lo) return hi;
        var key = (v, hi, lo);
        if (unique.TryGetValue(key, out int id)) return id;
        nodes.Add(key);
        id = nodes.Count - 1;
        unique[key] = id;
        return id;
    }

    int Apply(int op, int a, int b)
    {
        if (op == OpAnd)
        {
            if (a == False || b == False) return False;
            if (a == True) return b;
            if (b == True) return a;
        }
        else
        {
            if (a == True || b == True) return True;
            if (a == False) return b;
            if (b == False) return a;
        }
        if (a == b) return a;
        if (a > b) (a, b) = (b, a);   // both ops commute: one memo entry per pair

        var key = (op, a, b);
        if (applyMemo.TryGetValue(key, out int r)) return r;

        var na = nodes[a];
        var nb = nodes[b];
        int v = Math.Min(na.Var, nb.Var);
        int aHi = na.Var == v ? na.Hi : a, aLo = na.Var == v ? na.Lo : a;
        int bHi = nb.Var == v ? nb.Hi : b, bLo = nb.Var == v ? nb.Lo : b;

        r = Make(v, Apply(op, aHi, bHi), Apply(op, aLo, bLo));
        applyMemo[key] = r;
        return r;
    }

    /// <summary>Builds the diagram for OR over cut sets of AND over events.</summary>
    public static (Bdd Bdd, int Root) FromCutSets(IEnumerable<int[]> cutSets)
    {
        var bdd = new Bdd();
        int root = False;
        foreach (var cs in cutSets)
        {
            int term = True;
            foreach (int v in cs.OrderByDescending(x => x)) term = bdd.And(term, bdd.Var(v));
            root = bdd.Or(root, term);
        }
        return (bdd, root);
    }

    /// <summary>Exact probability of <paramref name="root"/>, with p[i] for event i (independent events).</summary>
    public double Probability(int root, IReadOnlyList<double> p)
    {
        var memo = new Dictionary<int, double>();

        double P(int n)
        {
            if (n == False) return 0;
            if (n == True) return 1;
            if (memo.TryGetValue(n, out double known)) return known;
            var (v, hi, lo) = nodes[n];
            double x = p[v] * P(hi) + (1 - p[v]) * P(lo);
            memo[n] = x;
            return x;
        }

        return P(root);
    }
}
