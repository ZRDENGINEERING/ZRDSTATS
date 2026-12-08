using System.Globalization;
using System.Reflection;
using ZRDSTATS.FaultTree;

// zrdstats ft <model.ft> [--csv <folder>] [--max-order <n>]
string version = typeof(Quantify).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

if (args.Length < 2 || !args[0].Equals("ft", StringComparison.OrdinalIgnoreCase))
    return Usage();

string modelPath = args[1];
string? csvFolder = null;
int maxOrder = int.MaxValue;

for (int i = 2; i < args.Length; i++)
{
    switch (args[i].ToLowerInvariant())
    {
        case "--csv" when i + 1 < args.Length:
            csvFolder = args[++i];
            break;
        case "--max-order" when i + 1 < args.Length
                             && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0:
            maxOrder = n;
            i++;
            break;
        default:
            return Usage();
    }
}

try
{
    var model = ModelParser.ParseFile(modelPath);
    var result = Quantify.Run(model, maxOrder);
    Console.Write(Report.Text(result, Path.GetFileName(modelPath), version));

    if (csvFolder is not null)
    {
        Console.WriteLine();
        foreach (string path in Report.WriteCsv(result, csvFolder, Path.GetFileNameWithoutExtension(modelPath)))
            Console.WriteLine($"wrote {path}");
    }
    return 0;
}
catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return 1;
}

int Usage()
{
    Console.Error.WriteLine($"ZRDSTATS {version}");
    Console.Error.WriteLine("usage: zrdstats ft <model.ft> [--csv <folder>] [--max-order <n>]");
    Console.Error.WriteLine("  ft           fault tree: minimal cut sets, top-event probability, importance");
    Console.Error.WriteLine("  --csv        also write <model>_cutsets.csv and <model>_importance.csv to <folder>");
    Console.Error.WriteLine("  --max-order  drop cut sets with more than n events (large trees; approximate)");
    return 2;
}
