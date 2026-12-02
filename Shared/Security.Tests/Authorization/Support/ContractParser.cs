using System.Text.RegularExpressions;

namespace Shared.Security.Tests.Authorization.Support;

public enum ContractAccess
{
    Public,
    SignedIn,
    Admin
}

public sealed record ContractRoute(string Method, string Path, bool PathIsPrefix, ContractAccess Access, string Source)
{
    public bool Matches(RegisteredRoute route) =>
        route.Method == Method
        && (PathIsPrefix
            ? route.Path == Path || route.Path.StartsWith(Path + "/", StringComparison.Ordinal)
            : route.Path == Path);
}

public static partial class ContractParser
{
    private static readonly string[] Resources = ["brands", "filament-types", "categories"];

    public static IReadOnlyList<ContractRoute> Parse(string contractsDirectory)
    {
        var routes = new List<ContractRoute>();
        routes.AddRange(ParseFile(System.IO.Path.Combine(contractsDirectory, "admin-api.md"), pathDecidesAccess: false));
        routes.AddRange(ParseFile(System.IO.Path.Combine(contractsDirectory, "analytics-ingest.md"), pathDecidesAccess: true));
        return routes;
    }

    private static IEnumerable<ContractRoute> ParseFile(string file, bool pathDecidesAccess)
    {
        var source = System.IO.Path.GetFileName(file);

        foreach (var line in File.ReadLines(file))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith('|'))
            {
                continue;
            }

            var cells = CellSeparator().Split(trimmed.Trim('|')).Select(c => c.Trim()).ToArray();
            if (cells.Length < 3 || !MethodCell().IsMatch(cells[0]))
            {
                continue;
            }

            var methods = Verb().Matches(cells[0]).Select(m => m.Value).Distinct().ToList();

            foreach (Match token in BacktickedPath().Matches(cells[1]))
            {
                var raw = token.Groups[1].Value;
                var isPrefix = raw.EndsWith('…');
                raw = raw.TrimEnd('…');
                var query = raw.IndexOf('?');
                if (query >= 0)
                {
                    raw = raw[..query];
                }

                var paths = raw.Contains("{resource}", StringComparison.Ordinal)
                    ? Resources.Select(r => raw.Replace("{resource}", r, StringComparison.Ordinal))
                    : [raw];

                foreach (var path in paths)
                {
                    var normalized = RouteScanner.Normalize(path);
                    var access = pathDecidesAccess
                        ? (normalized.Contains("/admin", StringComparison.Ordinal) ? ContractAccess.Admin : ContractAccess.Public)
                        : Classify(cells[2]);

                    foreach (var method in methods)
                    {
                        yield return new ContractRoute(method, normalized, isPrefix, access, source);
                    }
                }
            }
        }
    }

    private static ContractAccess Classify(string authCell)
    {
        if (authCell.Contains("public", StringComparison.OrdinalIgnoreCase))
        {
            return ContractAccess.Public;
        }

        if (authCell.Contains("owner", StringComparison.OrdinalIgnoreCase)
            || authCell.Contains("authenticated", StringComparison.OrdinalIgnoreCase))
        {
            return ContractAccess.SignedIn;
        }

        if (authCell.Contains("**Admin**", StringComparison.Ordinal))
        {
            return ContractAccess.Admin;
        }

        throw new InvalidOperationException($"Unrecognised access description in the contract: '{authCell}'.");
    }

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex CellSeparator();

    [GeneratedRegex(@"^(GET|POST|PUT|DELETE|PATCH)(\s*[/,]\s*(GET|POST|PUT|DELETE|PATCH))*$")]
    private static partial Regex MethodCell();

    [GeneratedRegex("GET|POST|PUT|DELETE|PATCH")]
    private static partial Regex Verb();

    [GeneratedRegex(@"`(/[^`]*)`")]
    private static partial Regex BacktickedPath();
}
