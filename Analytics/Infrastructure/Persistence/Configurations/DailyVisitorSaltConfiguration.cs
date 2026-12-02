using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class DailyVisitorSaltConfiguration : IEntityTypeConfiguration<DailyVisitorSalt>
{
    public void Configure(EntityTypeBuilder<DailyVisitorSalt> builder)
    {
        builder.ToTable("DailyVisitorSalts");

        builder.HasKey(x => x.Day);
        builder.Property(x => x.Day).ValueGeneratedNever();
        builder.Property(x => x.Salt).IsRequired().HasColumnType("bytea");
    }
}