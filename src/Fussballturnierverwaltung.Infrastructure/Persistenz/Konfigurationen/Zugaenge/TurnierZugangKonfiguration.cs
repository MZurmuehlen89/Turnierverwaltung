using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Zugaenge;

public class TurnierZugangKonfiguration : IEntityTypeConfiguration<TurnierZugang>
{
    public void Configure(EntityTypeBuilder<TurnierZugang> builder)
    {
        builder.ToTable("TurnierZugaenge");
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Bezeichnung).HasMaxLength(TurnierZugang.MAX_BEZEICHNUNG);
        builder.Property(z => z.GeraeteKennung).HasMaxLength(64);

        // Zwei Geräte scannen denselben Code zugleich, oder der Administrator sperrt bzw. erneuert ihn im selben
        // Augenblick: Nur eine Änderung gewinnt, die andere wird mit dem neuen Stand wiederholt (TurnierZugangRepository).
        builder.Property(z => z.GeraeteKennung).IsConcurrencyToken();
        builder.Property(z => z.SchluesselGeschuetzt).IsConcurrencyToken();
        builder.Property(z => z.Gesperrt).IsConcurrencyToken();

        // Ohne Sammlung am Turnier: Klon und Export sollen Zugänge gar nicht erst zu sehen bekommen (#658 K10).
        builder.HasOne(z => z.TurnierInstanz)
            .WithMany()
            .HasForeignKey(z => z.TurnierInstanzId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
