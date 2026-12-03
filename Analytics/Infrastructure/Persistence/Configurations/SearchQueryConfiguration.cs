using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class SearchQueryConfiguration : IEntityTypeConfiguration<SearchQuery>
{
    public void Configure(EntityTypeBuilder<SearchQuery> builder)
    {
        builder.ToTable("SearchQueries", t => t.HasCheckConstraint(
            "CK_SearchQueries_Source",
            "\"Source\" IN ('search', 'assistant')"));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.Source)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToLowerInvariant(),
                v => Enum.Parse<SearchSource>(v, true));
        builder.Property(x => x.QueryNormalized).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ResultCount).IsRequired();

        builder.HasIndex(x => x.OccurredAt);
        builder.HasIndex(x => new { x.QueryNormalized, x.OccurredAt });
    }
}