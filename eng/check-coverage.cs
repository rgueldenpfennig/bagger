// Fails (exit code 1) when line or branch coverage in a Cobertura report is below the thresholds.
// Usage: dotnet run eng/check-coverage.cs -- <coverage.cobertura.xml> [minLinePercent] [minBranchPercent]
using System.Globalization;
using System.Xml.Linq;

if (args.Length < 1)
{
    Console.Error.WriteLine("Usage: dotnet run eng/check-coverage.cs -- <coverage.cobertura.xml> [minLine] [minBranch]");
    return 2;
}

var minLine = args.Length > 1 ? double.Parse(args[1], CultureInfo.InvariantCulture) : 95;
var minBranch = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 90;

var root = XDocument.Load(args[0]).Root ?? throw new InvalidOperationException("Empty coverage report.");
double Rate(XElement e, string name) => double.Parse(e.Attribute(name)!.Value, CultureInfo.InvariantCulture) * 100;

var line = Rate(root, "line-rate");
var branch = Rate(root, "branch-rate");
Console.WriteLine($"Line coverage:   {line:F1}% (minimum {minLine}%)");
Console.WriteLine($"Branch coverage: {branch:F1}% (minimum {minBranch}%)");

foreach (var cls in root.Descendants("class").Where(c => Rate(c, "line-rate") < 100))
{
    Console.WriteLine($"  not fully covered: {cls.Attribute("name")!.Value} ({cls.Attribute("filename")!.Value}) {Rate(cls, "line-rate"):F1}%");
}

if (line < minLine || branch < minBranch)
{
    Console.Error.WriteLine("Coverage is below the required threshold.");
    return 1;
}

return 0;
