using MarijanFinanceTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace MarijanFinanceTracker.Services;

public class FinanceDbContext(string dbPfad) : DbContext
{
    public DbSet<Eintrag> Eintraege => Set<Eintrag>();
    public DbSet<SettingsEntity> Settings => Set<SettingsEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSqlite($"Data Source={dbPfad}");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Eintrag>(e =>
        {
            e.ToTable("Eintraege");
            e.HasKey(x => x.Id);
            e.Property(x => x.Bezeichnung).IsRequired();
            e.Property(x => x.Kategorie).IsRequired();
            e.HasIndex(x => x.Typ);
            e.HasIndex(x => x.Datum);

            // Nur berechnete Anzeige-Eigenschaften ohne Setter, nicht Teil des Schemas
            e.Ignore(x => x.DatumFormatiert);
            e.Ignore(x => x.UhrzeitFormatiert);
            e.Ignore(x => x.BetragFormatiert);
            e.Ignore(x => x.KategorieAnzeige);
        });

        modelBuilder.Entity<SettingsEntity>().ToTable("Settings").HasKey(x => x.Id);
    }
}
