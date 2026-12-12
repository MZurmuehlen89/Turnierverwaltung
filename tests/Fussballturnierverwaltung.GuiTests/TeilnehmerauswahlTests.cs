using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Turnier mit Landesquote für die Teilnehmerauswahl (#573): aus einer Vorlage unter eindeutigem Namen
/// angelegt, die Quote im Turnierkopf gesetzt und gespeichert, dann in der Turnierdurchführung geöffnet.</summary>
internal static class QuotenTurnier
{
    public static (TurnierdurchfuehrungSeite Turnier, string Name) Anlegen(
        TurnierverwaltungApp app, string vorlage, string variante, Action<QuotenBereich> quotenSetzen)
    {
        string name = $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.AusVorlageErstellen(vorlage, variante, "2027", name);
        var kopf = turniere.Kopf();
        kopf.Auswaehlen(name);
        var quoten = turniere.Quoten();
        quoten.Aufklappen();
        quotenSetzen(quoten);
        kopf.Speichern();

        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen();
        turnier.GewaehltesTurnier.Should().Be(name, "die Turnierdurchführung zeigt das eben bearbeitete Turnier");
        return (turnier, name);
    }
}

/// <summary>„Töpfe automatisch befüllen“ nach Kontingent (#573): Die 2. Bundesliga hat Vereine aus ganz Deutschland
/// im Pool; ohne Kontingent nähme die Automatik nach der Ligapyramide die Bundesligisten. Mit dem Kontingent
/// „Deutschland · 2. Bundesliga · 18“, das die Vorlage seit #574 aus dem Seed mitbringt, kommen genau die Plätze der
/// zweiten Spielklasse in die Töpfe. Welche Vereine das sind, prüft <c>VorlagenAuslosungTests</c> als Unit-Test (#774);
/// hier nur die Verdrahtung: Kontingent aus dem Seed, Befüllen, Pool ohne Mängel.</summary>
public sealed class KontingentBefuellenTests(TurnierverwaltungApp app)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string SAISON = "Saison";

    [Fact]
    public void Kontingent_BefuelltDieToepfeUndErfuelltDasKontingent()
    {
        string name = app.Hauptfenster.TurnierAusVorlageErstellen("2. Bundesliga", "18 Teams");
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        var quoten = turniere.Quoten();
        quoten.Aufklappen();
        KontingentTurnier.Abwarten(() => quoten.Zeilen == 1 && quoten.Zeile(0).Ergibt == "2. Bundesliga, Plätze 1–18");
        quoten.Zeile(0).Should().Be(new QuotenZeile("Deutschland", "2 · 2. Bundesliga", true, 1, "2. Bundesliga, Plätze 1–18"),
            "die Vorlage bringt das Kontingent aus dem Seed mit");
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen(name);

        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(SAISON);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();

        auslosung.PoolMaengel.Should().BeEmpty("der Pool erfüllt das Kontingent");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
