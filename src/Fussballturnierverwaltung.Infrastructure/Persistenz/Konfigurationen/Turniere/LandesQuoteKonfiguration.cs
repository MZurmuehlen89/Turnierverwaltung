using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Turniere;

public class LandesQuoteKonfiguration : IEntityTypeConfiguration<LandesQuote>
{
    public void Configure(EntityTypeBuilder<LandesQuote> builder)
    {
        builder.ToTable("LandesQuoten");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Anzahl).IsRequired();
        // Je Kontingent eine Zeile (#866). NULL zählt mit, sonst gälten zwei Quoten für das ganze Land nicht als doppelt.
        builder.HasIndex(q => new { q.TurnierInstanzId, q.LandId, q.Spielklasse, q.AbPlatz, q.Pokalsieger })
            .IsUnique()
            .AreNullsDistinct(false);

        builder.HasOne(q => q.TurnierInstanz)
            .WithMany(t => t.LandesQuoten)
            .HasForeignKey(q => q.TurnierInstanzId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(q => q.Land)
            .WithMany()
            .HasForeignKey(q => q.LandId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
