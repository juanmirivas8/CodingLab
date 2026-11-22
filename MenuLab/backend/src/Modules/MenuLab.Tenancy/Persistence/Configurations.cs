using MenuLab.Tenancy.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MenuLab.Tenancy.Persistence;

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.ToTable("Organizations");
        b.HasKey(o => o.Id);
        b.Property(o => o.Id).ValueGeneratedNever();
        b.Property(o => o.Name).HasMaxLength(200);
    }
}

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> b)
    {
        b.ToTable("Brands");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(200);
        b.Ignore(x => x.LocaleDefaults);
        LocaleColumns.Configure(b);
        b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId);
    }
}

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> b)
    {
        b.ToTable("Locations");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Slug).HasMaxLength(80);
        b.HasIndex(x => x.Slug).IsUnique();
        b.Ignore(x => x.Locale);
        LocaleColumns.Configure(b);
        b.HasOne<Brand>().WithMany().HasForeignKey(x => x.BrandId);
    }
}

internal sealed class TableConfiguration : IEntityTypeConfiguration<Table>
{
    public void Configure(EntityTypeBuilder<Table> b)
    {
        b.ToTable("Tables");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Label).HasMaxLength(50);
        b.HasIndex(x => new { x.LocationId, x.Label }).IsUnique();
        b.HasOne<Location>().WithMany().HasForeignKey(x => x.LocationId);
    }
}

internal static class LocaleColumns
{
    public static void Configure<T>(EntityTypeBuilder<T> b) where T : class
    {
        b.Property<string>("DefaultLanguage").HasMaxLength(35);
        b.PrimitiveCollection<List<string>>("SupportedLanguages"); // JSON array in NVARCHAR(MAX)
        b.Property<string>("Currency").HasMaxLength(3);
        b.Property<string>("TimeZone").HasMaxLength(64);
        b.Property<Domain.TaxDisplayMode>("TaxDisplayMode").HasConversion<string>().HasMaxLength(20);
    }
}
