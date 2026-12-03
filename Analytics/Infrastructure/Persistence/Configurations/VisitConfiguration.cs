using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class VisitConfiguration : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> builder)
    {
        builder.ToTable("Visits");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.VisitorHash).IsRequired().HasColumnType("bytea");
        builder.Property(x => x.SessionKey).IsRequired().HasMaxLength(64);
        builder.Property(x => x.StartedAt).IsRequired();
        builder.Property(x => x.LastSeenAt).IsRequired();
        builder.Property(x => x.PageViewCount).IsRequired().HasDefaultValue(0);

        builder.HasIndex(x => x.SessionKey);
        builder.HasIndex(x => x.StartedAt);
    }
}