using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Zugaenge;

public class AnmeldeeintragKonfiguration : IEntityTypeConfiguration<Anmeldeeintrag>
{
    public void Configure(EntityTypeBuilder<Anmeldeeintrag> builder)
    {
        // Ohne Fremdschlüssel auf Benutzerkonten: Der Eintrag bleibt, wenn der Benutzer gelöscht wird (#846)
        builder.ToTable("Anmeldeprotokoll");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Name).HasMaxLength(Benutzerkonto.MAX_NAME);
        builder.Property(e => e.Netzadresse).HasMaxLength(Anmeldeeintrag.MAX_NETZADRESSE);
        builder.Property(e => e.Geraet).HasMaxLength(Anmeldeeintrag.GERAET_ZEICHEN);
        builder.Property(e => e.Grund).HasMaxLength(Anmeldeeintrag.MAX_GRUND);
        builder.HasIndex(e => e.BenutzerNummer);
        builder.HasIndex(e => e.ZeitUtc);
    }
}
