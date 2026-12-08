using System.Globalization;
using System.Text.RegularExpressions;

namespace ZRDSTATS.FaultTree;

/// <summary>
/// Reads the .ft text format. One definition per line, '#' starts a comment.
/// <code>
/// TOP        = OR(LEVEE, PUMPS)          # the first gate in the file is the top event
/// PUMPS      = ATLEAST(2, P_A, P_B, P_C) # k-of-n voting
/// P_A        p=0.05  "Pump A fails"      # basic event, optional description
/// </code>
/// </summary>
public static class ModelParser
{
    const string NamePattern = @"[A-Za-z_][\w\-\.]*";

    static readonly Regex GateRx = new(
        $@"^(?<name>{NamePattern})\s*=\s*(?<type>AND|OR|ATLEAST)\s*\((?<args>.*)\)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex EventRx = new(
        $@"^(?<name>{NamePattern})\s+p\s*=\s*(?<p>[0-9eE\.\-\+]+)\s*(?:""(?<desc>[^""]*)"")?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static FaultTreeModel ParseFile(string path) => Parse(File.ReadAllText(path), Path.GetFileName(path));

    public static FaultTreeModel Parse(string text, string source = "<text>")
    {
        var gates = new Dictionary<string, Gate>(StringComparer.OrdinalIgnoreCase);
        var events = new List<BasicEvent>();
        var eventsByName = new Dictionary<string, BasicEvent>(StringComparer.OrdinalIgnoreCase);
        string? top = null;

        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            int ln = i + 1;
            string line = StripComment(lines[i]).Trim();
            if (line.Length == 0) continue;

            Match m = GateRx.Match(line);
            if (m.Success)
            {
                string name = m.Groups["name"].Value;
                CheckNew(name, gates, eventsByName, source, ln);
                var type = Enum.Parse<GateType>(m.Groups["type"].Value, ignoreCase: true);
                var args = m.Groups["args"].Value.Split(',')
                    .Select(a => a.Trim()).Where(a => a.Length > 0).ToList();

                int k = 0;
                if (type == GateType.AtLeast)
                {
                    if (args.Count < 2 || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out k))
                        throw Error(source, ln, "ATLEAST needs the vote count first, e.g. ATLEAST(2, A, B, C)");
                    args.RemoveAt(0);
                    if (k < 1 || k > args.Count)
                        throw Error(source, ln, $"ATLEAST({k}, ...) must be between 1 and the {args.Count} inputs");
                }
                if (args.Count == 0) throw Error(source, ln, $"gate {name} has no inputs");
                var dup = args.GroupBy(a => a, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
                if (dup is not null) throw Error(source, ln, $"gate {name} lists '{dup.Key}' twice");

                gates[name] = new Gate { Name = name, Type = type, K = k, Inputs = args, Line = ln };
                top ??= name;
                continue;
            }

            m = EventRx.Match(line);
            if (m.Success)
            {
                string name = m.Groups["name"].Value;
                CheckNew(name, gates, eventsByName, source, ln);
                if (!double.TryParse(m.Groups["p"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double p)
                    || p < 0 || p > 1)
                    throw Error(source, ln, $"{name}: probability must be a number from 0 to 1");

                var ev = new BasicEvent { Name = name, P = p, Description = m.Groups["desc"].Value, Index = events.Count };
                events.Add(ev);
                eventsByName[name] = ev;
                continue;
            }

            throw Error(source, ln, $"can't read: {line}");
        }

        if (top is null) throw new FormatException($"{source}: no gates found (the first gate is the top event)");

        foreach (var g in gates.Values)
            foreach (string input in g.Inputs)
                if (!gates.ContainsKey(input) && !eventsByName.ContainsKey(input))
                    throw Error(source, g.Line, $"{g.Name}: '{input}' is not defined as a gate or basic event");

        var reached = CheckCyclesAndReach(gates, top, source);
        var warnings = gates.Keys.Concat(eventsByName.Keys)
            .Where(n => !reached.Contains(n))
            .Select(n => $"'{n}' is defined but not used under {top}")
            .ToList();

        return new FaultTreeModel
        {
            Top = top,
            Gates = gates,
            Events = events,
            EventsByName = eventsByName,
            Warnings = warnings,
        };
    }

    static string StripComment(string line)
    {
        // '#' inside a quoted description is kept
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') quoted = !quoted;
            else if (line[i] == '#' && !quoted) return line[..i];
        }
        return line;
    }

    static void CheckNew(string name, Dictionary<string, Gate> gates, Dictionary<string, BasicEvent> events, string source, int ln)
    {
        if (gates.ContainsKey(name) || events.ContainsKey(name))
            throw Error(source, ln, $"'{name}' is defined twice");
    }

    /// <summary>Depth-first walk from the top: rejects loops, returns every name reached.</summary>
    static HashSet<string> CheckCyclesAndReach(Dictionary<string, Gate> gates, string top, string source)
    {
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var onPath = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Visit(string name)
        {
            if (done.Contains(name)) return;
            if (!gates.TryGetValue(name, out var g)) { done.Add(name); return; }
            if (!onPath.Add(name)) throw Error(source, g.Line, $"gate {name} feeds back into itself");
            foreach (string input in g.Inputs) Visit(input);
            onPath.Remove(name);
            done.Add(name);
        }

        Visit(top);
        return done;
    }

    static FormatException Error(string source, int line, string message) => new($"{source}, line {line}: {message}");
}
