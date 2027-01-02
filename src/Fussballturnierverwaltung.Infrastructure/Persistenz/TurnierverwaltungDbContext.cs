using System.Reflection;
using Fussballturnierverwaltung.Application.Zugaenge;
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
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

public class TurnierverwaltungDbContext : DbContext
{
    private const string TURNIER_ID = nameof(TurnierRunde.TurnierInstanzId);

    private readonly IAktuellerBenutzer? _benutzer;
    private readonly TimeProvider _zeit;

    /// <param name="benutzer">Wessen Turniere der Kontext zeigt (#659). Ohne ihn (Entwurfszeit, Werkzeuge, Tests) alle,
    /// und nichts wird gestempelt (#660).</param>
    public TurnierverwaltungDbContext(
        DbContextOptions<TurnierverwaltungDbContext> options, IAktuellerBenutzer? benutzer = null, TimeProvider? zeit = null)
        : base(options) => (_benutzer, _zeit) = (benutzer, zeit ?? TimeProvider.System);

    /// <summary>Gesetzt, solange der Seed läuft: Was er anlegt, hat ein Datum, aber keinen Benutzer (#660).</summary>
    internal bool OhneBenutzer { get; set; }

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
    public DbSet<Entscheidungsspielregel> Entscheidungsspielregeln => Set<Entscheidungsspielregel>();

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
    public DbSet<Anmeldeeintrag> Anmeldeprotokoll => Set<Anmeldeeintrag>();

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
        SichtbarkeitEinrichten(modelBuilder);
    }

    // ── Sichtbarkeit (#659) ───────────────────────────────────────────────

    // EF liest beide Eigenschaften bei jeder Abfrage neu: Ein Turnier, das während der Sitzung dazukommt, ist ohne Neuladen da.
    private bool AlleTurniereSichtbar => _benutzer is null || _benutzer.Aktuell.Art != BenutzerArt.Helfer;

    private List<int> SichtbareTurniere => _benutzer is null ? [] : [.. _benutzer.Aktuell.Turniere.Sichtbare];

    /// <summary>Ein Turnier, das der Benutzer nicht sehen darf, gilt für jede Abfrage als nicht vorhanden. Der Filter steht an
    /// allem, was die Turnier-Id selbst trägt, und kommt deshalb ohne Verknüpfung aus. Was darunter hängt (Ergebnisse, Töpfe,
    /// Übergangsregeln), ist nur über seinen unsichtbaren Elternsatz zu finden.</summary>
    private void SichtbarkeitEinrichten(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TurnierInstanz>().HasQueryFilter(t => AlleTurniereSichtbar || SichtbareTurniere.Contains(t.Id));
#pragma warning disable S3011 // eigene private Methode; Reflexion nur, weil der Typ erst aus dem Modell kommt
        var filtern = typeof(TurnierverwaltungDbContext).GetMethod(nameof(NachTurnierFiltern), BindingFlags.Instance | BindingFlags.NonPublic)!;
#pragma warning restore S3011
        foreach (var typ in modelBuilder.Model.GetEntityTypes().Where(t => t.FindProperty(TURNIER_ID) is not null).Select(t => t.ClrType).ToList())
            filtern.MakeGenericMethod(typ).Invoke(this, [modelBuilder]);
    }

    private void NachTurnierFiltern<T>(ModelBuilder modelBuilder) where T : class =>
        modelBuilder.Entity<T>().HasQueryFilter(e => AlleTurniereSichtbar || SichtbareTurniere.Contains(EF.Property<int>(e, TURNIER_ID)));

    // EF warnt, dass Kinder ohne eigenen Filter mit ihrem unsichtbaren Elternsatz verschwinden: genau das ist gewollt.
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
        // Hier statt in der Registrierung: Er läuft damit nach der Turniersperre und auch in den Tests.
        if (_benutzer is not null)
            optionsBuilder.AddInterceptors(new Protokollstempel(_benutzer, _zeit));
    }
}
