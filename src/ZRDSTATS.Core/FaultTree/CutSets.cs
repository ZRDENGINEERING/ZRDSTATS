namespace ZRDSTATS.FaultTree;

/// <summary>
/// Minimal cut sets: the smallest combinations of basic events that cause the top event.
/// Bottom-up expansion (MOCUS family) with minimization after every gate.
/// A cut set is a sorted array of basic-event indices.
/// </summary>
public static class CutSets
{
    /// <param name="maxOrder">Drop cut sets with more events than this (truncation; results become approximate).</param>
    public static List<int[]> Minimal(FaultTreeModel model, int maxOrder = int.MaxValue)
    {
        var memo = new Dictionary<string, List<int[]>>(StringComparer.OrdinalIgnoreCase);
        return Expand(model, model.Top, memo, maxOrder);
    }

    static List<int[]> Expand(FaultTreeModel model, string name, Dictionary<string, List<int[]>> memo, int maxOrder)
    {
        if (model.EventsByName.TryGetValue(name, out var ev)) return [[ev.Index]];
        if (memo.TryGetValue(name, out var known)) return known;

        var gate = model.Gates[name];
        var inputs = gate.Inputs.Select(i => Expand(model, i, memo, maxOrder)).ToList();

        List<int[]> result = gate.Type switch
        {
            GateType.Or => inputs.SelectMany(x => x).ToList(),
            GateType.And => AndAll(inputs, maxOrder),
            GateType.AtLeast => Combinations(inputs.Count, gate.K)
                .SelectMany(pick => AndAll(pick.Select(j => inputs[j]).ToList(), maxOrder))
                .ToList(),
            _ => throw new InvalidOperationException($"unknown gate type {gate.Type}"),
        };

        result = Minimize(result);
        memo[name] = result;
        return result;
    }

    /// <summary>AND of several inputs: every combination of one cut set from each, unioned.</summary>
    static List<int[]> AndAll(List<List<int[]>> inputs, int maxOrder)
    {
        List<int[]> acc = [[]];
        foreach (var input in inputs)
        {
            var next = new List<int[]>(acc.Count * input.Count);
            foreach (var a in acc)
                foreach (var b in input)
                {
                    int[] u = Union(a, b);
                    if (u.Length <= maxOrder) next.Add(u);
                }
            acc = Minimize(next);
        }
        return acc;
    }

    /// <summary>Removes duplicates and any set that contains a smaller set (absorption).</summary>
    public static List<int[]> Minimize(List<int[]> sets)
    {
        var ordered = sets.Distinct(SetComparer.Instance).OrderBy(s => s.Length).ToList();
        var keep = new List<int[]>();
        foreach (var s in ordered)
            if (!keep.Any(k => IsSubset(k, s))) keep.Add(s);
        return keep;
    }

    static int[] Union(int[] a, int[] b)
    {
        var r = new List<int>(a.Length + b.Length);
        int i = 0, j = 0;
        while (i < a.Length || j < b.Length)
        {
            if (j == b.Length || (i < a.Length && a[i] < b[j])) r.Add(a[i++]);
            else if (i == a.Length || b[j] < a[i]) r.Add(b[j++]);
            else { r.Add(a[i]); i++; j++; }
        }
        return r.ToArray();
    }

    /// <summary>True if sorted <paramref name="small"/> is contained in sorted <paramref name="big"/>.</summary>
    static bool IsSubset(int[] small, int[] big)
    {
        if (small.Length > big.Length) return false;
        int j = 0;
        foreach (int x in small)
        {
            while (j < big.Length && big[j] < x) j++;
            if (j == big.Length || big[j] != x) return false;
            j++;
        }
        return true;
    }

    /// <summary>All ways to pick k of n indices, in increasing order.</summary>
    static IEnumerable<int[]> Combinations(int n, int k)
    {
        var pick = Enumerable.Range(0, k).ToArray();
        while (true)
        {
            yield return (int[])pick.Clone();
            int i = k - 1;
            while (i >= 0 && pick[i] == n - k + i) i--;
            if (i < 0) yield break;
            pick[i]++;
            for (int j = i + 1; j < k; j++) pick[j] = pick[j - 1] + 1;
        }
    }

    sealed class SetComparer : IEqualityComparer<int[]>
    {
        public static readonly SetComparer Instance = new();
        public bool Equals(int[]? x, int[]? y) => x!.AsSpan().SequenceEqual(y);
        public int GetHashCode(int[] s)
        {
            var h = new HashCode();
            foreach (int x in s) h.Add(x);
            return h.ToHashCode();
        }
    }
}
