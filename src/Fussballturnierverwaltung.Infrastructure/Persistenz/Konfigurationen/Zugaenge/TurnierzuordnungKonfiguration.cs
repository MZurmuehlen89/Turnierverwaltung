using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Zugaenge;

public class TurnierzuordnungKonfiguration : IEntityTypeConfiguration<Turnierzuordnung>
{
    public void Configure(EntityTypeBuilder<Turnierzuordnung> builder)
    {
        builder.ToTable("Turnierzuordnungen");
        builder.HasKey(z => z.Id);
        builder.HasIndex(z => new { z.BenutzerkontoId, z.TurnierInstanzId }).IsUnique();

        // Ohne Sammlung am Turnier: Klon und Export sollen das Team gar nicht erst zu sehen bekommen (#847 K8).
        builder.HasOne(z => z.TurnierInstanz)
            .WithMany()
            .HasForeignKey(z => z.TurnierInstanzId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(z => z.Benutzerkonto)
            .WithMany()
            .HasForeignKey(z => z.BenutzerkontoId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
