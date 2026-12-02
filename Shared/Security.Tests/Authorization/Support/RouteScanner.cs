using System.Text.RegularExpressions;

namespace Shared.Security.Tests.Authorization.Support;

public sealed record RegisteredRoute(
    string Service,
    string Method,
    string Path,
    bool AdminOnly,
    bool RequiresAuthentication,
    string Source)
{
    public string Key => $"{Method} {Path}";
}

public static partial class RouteScanner
{
    public static readonly string[] Services = ["Auth", "Catalog", "Inventory", "Orders", "Payments", "Analytics"];

    public static IReadOnlyList<RegisteredRoute> Scan(string repositoryRoot)
    {
        var routes = new List<RegisteredRoute>();
        foreach (var service in Services)
        {
            routes.AddRange(ScanService(repositoryRoot, service));
        }

        return routes;
    }

    private static IEnumerable<RegisteredRoute> ScanService(string repositoryRoot, string service)
    {
        var host = System.IO.Path.Combine(repositoryRoot, service, service);
        var endpointFiles = Directory.GetFiles(System.IO.Path.Combine(host, "Endpoints"), "*.cs", SearchOption.AllDirectories);
        var program = SourceMask.Apply(File.ReadAllText(System.IO.Path.Combine(host, "Program.cs")));
        var programOriginal = File.ReadAllText(System.IO.Path.Combine(host, "Program.cs"));

        var groups = GroupDeclaration().Matches(program)
            .ToDictionary(m => m.Groups[1].Value, m => Literal(programOriginal, m.Groups[2]));

        if (groups.Count == 0)
        {
            return endpointFiles.SelectMany(file => RoutesIn(service, file, string.Empty));
        }

        var routes = new List<RegisteredRoute>();
        foreach (Match registration in GroupRegistration().Matches(program))
        {
            if (!groups.TryGetValue(registration.Groups[1].Value, out var prefix))
            {
                continue;
            }

            var method = registration.Groups[2].Value;
            var declaringFiles = endpointFiles
                .Where(file => Regex.IsMatch(SourceMask.Apply(File.ReadAllText(file)), $@"IEndpointRouteBuilder\s+{method}\s*\("))
                .ToList();

            if (declaringFiles.Count != 1)
            {
                throw new InvalidOperationException(
                    $"{service}: expected exactly one endpoint file declaring {method}, found {declaringFiles.Count}.");
            }

            routes.AddRange(RoutesIn(service, declaringFiles[0], prefix));
        }

        return routes;
    }

    private static IEnumerable<RegisteredRoute> RoutesIn(string service, string file, string prefix)
    {
        var original = File.ReadAllText(file);
        var masked = SourceMask.Apply(original);

        foreach (Match call in MapCall().Matches(masked))
        {
            var verb = call.Groups[1].Value.ToUpperInvariant();
            var path = Join(prefix, Literal(original, call.Groups[2]));

            var open = masked.IndexOf('(', call.Index + 1);
            var end = SourceMask.FindClosing(masked, open, '(', ')');

            var adminOnly = false;
            var requiresAuthentication = false;
            var cursor = end + 1;

            while (true)
            {
                while (cursor < masked.Length && char.IsWhiteSpace(masked[cursor]))
                {
                    cursor++;
                }

                if (cursor >= masked.Length || masked[cursor] != '.')
                {
                    break;
                }

                cursor++;
                var name = ChainName().Match(masked, cursor);
                if (!name.Success)
                {
                    break;
                }

                cursor = name.Index + name.Length;
                if (cursor < masked.Length && masked[cursor] == '<')
                {
                    cursor = SourceMask.FindClosing(masked, cursor, '<', '>') + 1;
                }

                var arguments = string.Empty;
                if (cursor < masked.Length && masked[cursor] == '(')
                {
                    var close = SourceMask.FindClosing(masked, cursor, '(', ')');
                    arguments = original[cursor..(close + 1)];
                    cursor = close + 1;
                }

                if (name.Value.Trim() == "RequireAuthorization")
                {
                    requiresAuthentication = true;
                    adminOnly |= arguments.Contains("AdminOnly", StringComparison.Ordinal);
                }
            }

            yield return new RegisteredRoute(
                service,
                verb,
                Normalize(path),
                adminOnly,
                requiresAuthentication,
                System.IO.Path.GetFileName(file));
        }
    }

    public static string Normalize(string path)
    {
        var normalized = BraceSegment().Replace(path.ToLowerInvariant(), "{}");
        normalized = normalized.TrimEnd('/');
        return normalized.Length == 0 ? "/" : normalized;
    }

    private static string Join(string prefix, string path)
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return prefix.Length == 0 ? "/" : prefix;
        }

        return prefix.TrimEnd('/') + "/" + path.TrimStart('/');
    }

    private static string Literal(string original, Group group) => original.Substring(group.Index, group.Length);

    [GeneratedRegex(@"var\s+(\w+)\s*=\s*app\.MapGroup\(""([^""]*)""\)\s*;")]
    private static partial Regex GroupDeclaration();

    [GeneratedRegex(@"\b(\w+)\.(Map\w+)\(\)\s*;")]
    private static partial Regex GroupRegistration();

    [GeneratedRegex(@"\.Map(Get|Post|Put|Delete|Patch)\(\s*""([^""]*)""")]
    private static partial Regex MapCall();

    [GeneratedRegex(@"\G\s*[A-Za-z_]\w*")]
    private static partial Regex ChainName();

    [GeneratedRegex(@"\{[^}/]*\}")]
    private static partial Regex BraceSegment();
}
