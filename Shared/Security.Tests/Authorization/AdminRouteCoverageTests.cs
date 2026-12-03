using FluentAssertions;
using Shared.Security.Tests.Authorization.Support;

namespace Shared.Security.Tests.Authorization;

public class AdminRouteCoverageTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static readonly IReadOnlyList<RegisteredRoute> Registered = RouteScanner.Scan(RepositoryRoot);

    private static readonly IReadOnlyList<ContractRoute> Contract = ContractParser.Parse(
        Path.Combine(RepositoryRoot, "specs", "001-admin-dashboard-rbac", "contracts"));

    private static readonly string[] OpenToAnonymousCallers =
    [
        "GET /brands",
        "GET /categories",
        "GET /filament-types",
        "GET /inventory/{}",
        "GET /products",
        "GET /products/{}",
        "GET /products/{}/attributes",
        "GET /products/{}/model",
        "GET /products/{}/relations",
        "POST /analytics/events",
        "POST /auth/google",
        "POST /auth/login",
        "POST /auth/refresh",
        "POST /auth/register",
        "POST /orders"
    ];

    [Fact]
    public void The_scan_finds_the_routes_of_every_service()
    {
        Registered.Select(r => r.Service).Distinct().Should().BeEquivalentTo(RouteScanner.Services);
        Registered.Should().HaveCountGreaterThan(70);
        Contract.Count(c => c.Access == ContractAccess.Admin).Should().BeGreaterThan(50);
    }

    [Fact]
    public void Every_admin_route_in_the_contract_is_registered_with_the_AdminOnly_policy()
    {
        var problems = new List<string>();

        foreach (var contractRoute in Contract.Where(c => c.Access == ContractAccess.Admin))
        {
            var matches = Registered.Where(contractRoute.Matches).ToList();
            if (matches.Count == 0)
            {
                problems.Add($"{contractRoute.Method} {contractRoute.Path} is in the contract but is not registered");
                continue;
            }

            problems.AddRange(matches
                .Where(m => !m.AdminOnly)
                .Select(m => $"{m.Method} {m.Path} ({m.Service}/{m.Source}) is an admin route without AdminOnly"));
        }

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Every_signed_in_route_in_the_contract_requires_authentication()
    {
        var problems = new List<string>();

        foreach (var contractRoute in Contract.Where(c => c.Access == ContractAccess.SignedIn))
        {
            var matches = Registered.Where(contractRoute.Matches).ToList();
            if (matches.Count == 0)
            {
                problems.Add($"{contractRoute.Method} {contractRoute.Path} is in the contract but is not registered");
                continue;
            }

            problems.AddRange(matches
                .Where(m => !m.RequiresAuthentication)
                .Select(m => $"{m.Method} {m.Path} ({m.Service}/{m.Source}) requires no authentication"));
        }

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Every_route_registered_with_AdminOnly_is_documented_as_an_admin_route()
    {
        var undocumented = Registered
            .Where(r => r.AdminOnly)
            .Where(r => !Contract.Any(c => c.Access == ContractAccess.Admin && c.Matches(r)))
            .Select(r => $"{r.Method} {r.Path} ({r.Service}/{r.Source})")
            .ToList();

        undocumented.Should().BeEmpty();
    }

    [Fact]
    public void Routes_that_need_no_sign_in_are_exactly_the_expected_public_ones()
    {
        var open = Registered
            .Where(r => !r.RequiresAuthentication)
            .Select(r => r.Key)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();

        open.Should().Equal(OpenToAnonymousCallers.OrderBy(k => k, StringComparer.Ordinal));
    }

    [Fact]
    public void Public_routes_in_the_contract_are_never_registered_as_admin_only()
    {
        var conflicts = Contract
            .Where(c => c.Access == ContractAccess.Public && !c.PathIsPrefix)
            .SelectMany(c => Registered.Where(c.Matches).Where(r => r.AdminOnly))
            .Where(r => !Contract.Any(c => c.Access == ContractAccess.Admin && c.Matches(r)))
            .Select(r => $"{r.Method} {r.Path} ({r.Service}/{r.Source})")
            .ToList();

        conflicts.Should().BeEmpty();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "specs", "001-admin-dashboard-rbac", "contracts")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root with specs/001-admin-dashboard-rbac was not found.");
    }
}
