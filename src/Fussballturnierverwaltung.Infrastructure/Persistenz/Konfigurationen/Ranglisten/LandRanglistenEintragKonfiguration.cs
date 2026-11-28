using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Ranglisten;

public class LandRanglistenEintragKonfiguration : IEntityTypeConfiguration<LandRanglistenEintrag>
{
    public void Configure(EntityTypeBuilder<LandRanglistenEintrag> builder)
    {
        builder.ToTable("LandRanglistenEintraege");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Rang).IsRequired();
        builder.Property(e => e.Punkte).HasPrecision(9, 3);

        builder.HasOne(e => e.Rangliste)
            .WithMany(r => r.LandEintraege)
            .HasForeignKey(e => e.RanglisteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Land)
            .WithMany()
            .HasForeignKey(e => e.LandId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.RanglisteId, e.LandId }).IsUnique();
    }
}
