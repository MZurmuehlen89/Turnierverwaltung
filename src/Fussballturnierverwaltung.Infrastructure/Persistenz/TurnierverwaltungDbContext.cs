using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Simulation;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

public class TurnierverwaltungDbContext : DbContext
{
    public TurnierverwaltungDbContext(DbContextOptions<TurnierverwaltungDbContext> options)
        : base(options) { }

    /// <summary>Das Turnier, in dem ein Repository gerade per <c>ExecuteDelete</c> löscht. Ohne diese Angabe weist
    /// <see cref="Turniersperre"/> den Befehl ab (#659).</summary>
    internal int? LoeschtInTurnier { get; set; }

    // Stammdaten
    public DbSet<Verband> Verbaende => Set<Verband>();
    public DbSet<Land> Laender => Set<Land>();
    public DbSet<Mannschaft> Mannschaften => Set<Mannschaft>();

    // Regelwerke
    public DbSet<Regelwerk> Regelwerke => Set<Regelwerk>();
    public DbSet<PunkteRegel> PunkteRegeln => Set<PunkteRegel>();
    public DbSet<EntscheidungsVerfahren> Entscheidungsverfahren => Set<EntscheidungsVerfahren>();
    public DbSet<RankingRegel> RankingRegeln => Set<RankingRegel>();
    public DbSet<RankingRegelSet> RankingRegelSets => Set<RankingRegelSet>();
    public DbSet<RankingRegelSetEintrag> RankingRegelSetEintraege => Set<RankingRegelSetEintrag>();

    // Turniere
    public DbSet<TurnierInstanz> TurnierInstanzen => Set<TurnierInstanz>();
    public DbSet<TurnierRunde> TurnierRunden => Set<TurnierRunde>();
    public DbSet<Uebergangsregel> Uebergangsregeln => Set<Uebergangsregel>();
    public DbSet<VerbandsQuote> VerbandsQuoten => Set<VerbandsQuote>();
    public DbSet<LandesQuote> LandesQuoten => Set<LandesQuote>();
    public DbSet<TurnierGastgeber> TurnierGastgeber => Set<TurnierGastgeber>();
    public DbSet<TurnierTitelverteidiger> TurnierTitelverteidiger => Set<TurnierTitelverteidiger>();
    public DbSet<TabellenBereich> TabellenBereiche => Set<TabellenBereich>();

    // Spiele
    public DbSet<Spiel> Spiele => Set<Spiel>();
    public DbSet<SpielErgebnis> SpielErgebnisse => Set<SpielErgebnis>();
    public DbSet<SpielEreignis> SpielEreignisse => Set<SpielEreignis>();

    // Auslosungen
    public DbSet<Auslosung> Auslosungen => Set<Auslosung>();
    public DbSet<Lostopf> Lostoepfe => Set<Lostopf>();
    public DbSet<LostopfEintrag> LostopfEintraege => Set<LostopfEintrag>();
    public DbSet<AuslosungsRegel> AuslosungsRegeln => Set<AuslosungsRegel>();
    public DbSet<AuslosungsErgebnis> AuslosungsErgebnisse => Set<AuslosungsErgebnis>();

    // Turnierbaum
    public DbSet<TurnierBaum> TurnierBaeume => Set<TurnierBaum>();
    public DbSet<TurnierBaumKnoten> TurnierBaumKnotenMenge => Set<TurnierBaumKnoten>();

    // Simulation
    public DbSet<SimulationsLauf> SimulationsLaeufe => Set<SimulationsLauf>();

    // Ranglisten
    public DbSet<Rangliste> Ranglisten => Set<Rangliste>();
    public DbSet<RanglistenEintrag> RanglistenEintraege => Set<RanglistenEintrag>();
    public DbSet<LandRanglistenEintrag> LandRanglistenEintraege => Set<LandRanglistenEintrag>();
    public DbSet<RanglistenAbschnitt> RanglistenAbschnitte => Set<RanglistenAbschnitt>();

    // Zugänge
    public DbSet<Benutzerkonto> Benutzerkonten => Set<Benutzerkonto>();
    public DbSet<Turnierzuordnung> Turnierzuordnungen => Set<Turnierzuordnung>();

    // Deutsche Sortierung (ICU de-DE) für jede Textspalte (#49): Umlaute sortieren wie unter SQL Server („Österreich“
    // vor „Polen“), und zwar unabhängig davon, mit welcher Sortierung die Datenbank angelegt wurde – das
    // Einrichtungsskript setzt de-DE, eine von der App selbst angelegte Datenbank (GUI-Tests, Erststart) bekäme sonst
    // die Voreinstellung des Servers. Deterministisch, also Gleichheit mit Groß/klein wie bisher in Stufe 1 geprüft.
    public const string SORTIERUNG = "deutsch";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().UseCollation(SORTIERUNG);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasCollation(SORTIERUNG, locale: "de-DE", provider: "icu", deterministic: true);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TurnierverwaltungDbContext).Assembly);
    }
}
