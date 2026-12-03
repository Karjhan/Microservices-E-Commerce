using System.Text;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Privacy;

namespace UnitTests.Infrastructure;

public class VisitorHasherTests
{
    private readonly VisitorHasher _hasher = new();
    private static readonly byte[] SaltA = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private static readonly byte[] SaltB = Enumerable.Range(101, 32).Select(i => (byte)i).ToArray();
    private const string Ip = "203.0.113.42";
    private const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0.0.0 Safari/537.36";

    [Fact]
    public void Hash_is_32_bytes()
    {
        _hasher.Hash(SaltA, Ip, Agent).Should().HaveCount(32);
    }

    [Fact]
    public void Same_salt_and_same_visitor_give_the_same_hash()
    {
        _hasher.Hash(SaltA, Ip, Agent).Should().Equal(_hasher.Hash(SaltA, Ip, Agent));
    }

    [Fact]
    public void Hash_changes_when_the_daily_salt_changes()
    {
        _hasher.Hash(SaltA, Ip, Agent).Should().NotEqual(_hasher.Hash(SaltB, Ip, Agent));
    }

    [Fact]
    public void Different_address_or_user_agent_gives_a_different_hash()
    {
        var baseline = _hasher.Hash(SaltA, Ip, Agent);

        _hasher.Hash(SaltA, "203.0.113.43", Agent).Should().NotEqual(baseline);
        _hasher.Hash(SaltA, Ip, Agent + " ").Should().NotEqual(baseline);
    }

    [Fact]
    public void Address_and_user_agent_cannot_be_swapped_to_collide()
    {
        _hasher.Hash(SaltA, "a", "bc").Should().NotEqual(_hasher.Hash(SaltA, "ab", "c"));
    }

    [Fact]
    public void Hash_does_not_contain_the_raw_address_or_user_agent()
    {
        var hash = _hasher.Hash(SaltA, Ip, Agent);

        var text = Encoding.UTF8.GetString(hash);
        text.Should().NotContain(Ip);
        text.Should().NotContain("Mozilla");
        Convert.ToHexString(hash).Should().NotContain(Convert.ToHexString(Encoding.UTF8.GetBytes(Ip)));
    }

    [Fact]
    public void Missing_values_still_hash()
    {
        _hasher.Hash(SaltA, null, null).Should().HaveCount(32);
    }

    [Fact]
    public void Stored_visit_data_has_no_place_for_a_raw_address_or_user_agent()
    {
        typeof(Visit).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
            nameof(Visit.Id),
            nameof(Visit.VisitorHash),
            nameof(Visit.SessionKey),
            nameof(Visit.StartedAt),
            nameof(Visit.LastSeenAt),
            nameof(Visit.PageViewCount),
            nameof(Visit.PageViews));

        typeof(PageView).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
            nameof(PageView.Id),
            nameof(PageView.OccurredAt),
            nameof(PageView.VisitId),
            nameof(PageView.Path),
            nameof(PageView.ProductId),
            nameof(PageView.Visit));

        typeof(SearchQuery).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
            nameof(SearchQuery.Id),
            nameof(SearchQuery.OccurredAt),
            nameof(SearchQuery.Source),
            nameof(SearchQuery.QueryNormalized),
            nameof(SearchQuery.ResultCount));
    }
}