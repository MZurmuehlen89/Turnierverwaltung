using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Zugaenge;

public class BenutzerkontoKonfiguration : IEntityTypeConfiguration<Benutzerkonto>
{
    public void Configure(EntityTypeBuilder<Benutzerkonto> builder)
    {
        builder.ToTable("Benutzerkonten");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Name).HasMaxLength(Benutzerkonto.MAX_NAME);
        builder.Property(k => k.GeraeteKennung).HasMaxLength(64);

        // Zwei Geräte scannen denselben Code zugleich, oder der Administrator deaktiviert, löscht oder erneuert ihn im
        // selben Augenblick: Nur eine Änderung gewinnt, die andere wird mit dem neuen Stand wiederholt (BenutzerkontoRepository).
        builder.Property(k => k.GeraeteKennung).IsConcurrencyToken();
        builder.Property(k => k.SchluesselGeschuetzt).IsConcurrencyToken();
        builder.Property(k => k.Deaktiviert).IsConcurrencyToken();
        builder.Property(k => k.LetzteAnmeldung).IsConcurrencyToken();
    }
}
