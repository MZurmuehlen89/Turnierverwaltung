using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Konfigurationen.Regelwerke;

public class EntscheidungsspielregelKonfiguration : IEntityTypeConfiguration<Entscheidungsspielregel>
{
    public void Configure(EntityTypeBuilder<Entscheidungsspielregel> builder)
    {
        builder.ToTable("Entscheidungsspielregeln");
        builder.HasKey(r => r.Id);

        builder.HasOne(r => r.RankingRegelSet)
            .WithMany(s => s.Entscheidungsspielregeln)
            .HasForeignKey(r => r.RankingRegelSetId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => new { r.RankingRegelSetId, r.Anlass }).IsUnique();
    }
}
