using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class PageViewConfiguration : IEntityTypeConfiguration<PageView>
{
    public void Configure(EntityTypeBuilder<PageView> builder)
    {
        builder.ToTable("PageViews");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.Path).IsRequired().HasMaxLength(300);

        builder.HasOne(x => x.Visit)
            .WithMany(x => x.PageViews)
            .HasForeignKey(x => x.VisitId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.OccurredAt);
        builder.HasIndex(x => new { x.ProductId, x.OccurredAt });
        builder.HasIndex(x => x.VisitId);
    }
}