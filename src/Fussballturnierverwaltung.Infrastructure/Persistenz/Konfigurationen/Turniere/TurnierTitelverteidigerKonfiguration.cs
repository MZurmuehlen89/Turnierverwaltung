using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Turniere;

public class TurnierTitelverteidigerKonfiguration : IEntityTypeConfiguration<TurnierTitelverteidiger>
{
    public void Configure(EntityTypeBuilder<TurnierTitelverteidiger> builder)
    {
        builder.ToTable("TurnierTitelverteidiger");
        builder.HasKey(g => g.Id);
        builder.HasIndex(g => new { g.TurnierInstanzId, g.MannschaftId }).IsUnique();

        builder.HasOne(g => g.TurnierInstanz)
            .WithMany(t => t.Titelverteidiger)
            .HasForeignKey(g => g.TurnierInstanzId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict statt Cascade: Mannschaft → TurnierInstanz → TurnierTitelverteidiger
        // wäre sonst ein zweiter Kaskadenpfad, den SQL Server ablehnte — analog Spiel → Mannschaft. Mit PostgreSQL (#49)
        // unverändert.
        builder.HasOne(g => g.Mannschaft)
            .WithMany()
            .HasForeignKey(g => g.MannschaftId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
