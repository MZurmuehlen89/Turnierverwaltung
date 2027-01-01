using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Umwandlung einer Runde zwischen Datenmodell, Formularzeile und Eingabe (#725). Zustandslos und je eine Zeile:
/// Was aus der ganzen Rundenliste oder den Übergangsregeln folgt, ermittelt der Aufrufer und übergibt es.</summary>
internal static class RundenZeilenAbbildung
{
    /// <summary>Zeile aus einer gespeicherten Runde; die Ranglisten-Optionen kommen aus den Auswahllisten des Formulars.</summary>
    public static RundeZeile ZuZeile(TurnierRunde r, StandardRanglisteOption standardRangliste, LaenderRanglisteOption laenderRangliste) => new()
    {
        Id = r.Id,
        Name = r.Name,
        Rundenart = r.Rundenart,
        EingangsMannschaftsanzahl = r.EingangsMannschaftsanzahl,
        AusgangsMannschaftsanzahl = r.AusgangsMannschaftsanzahl,
        GruppenAnzahl = r.GruppenAnzahl,
        AnzahlSpieltage = RundenKonfiguration.AusJson(r.KonfigurationJson).AnzahlSpieltage,
        MitRueckspiel = r.MitRueckspiel,
        AuswaertstorRegelAktiv = r.AuswaertstorRegelAktiv,
        NeutralerSpielort = r.NeutralerSpielort,
        Ueberraschungsfaktor = r.Ueberraschungsfaktor,
        Spielbedeutung = r.Spielbedeutung,
        Punktevortrag = r.Punktevortrag,
        Regelwerk = r.Regelwerk is not null ? new RegelwerkOption(r.Regelwerk.Name, r.Regelwerk) : RundeZeile.KeinRegelwerk,
        PaarungFestVorgegeben = r.PaarungFestVorgegeben,
        VorgegebeneAuslosungsart = RundenFormularViewModel.AuslosungsartVorgabeOptionFuer(r.VorgegebeneAuslosungsart),
        StandardRangliste = standardRangliste,
        Topfregel = r.Topfregel,
        LaenderRangliste = laenderRangliste,
        MeisterTopLaenderAnzahl = r.MeisterTopLaenderAnzahl,
        GegnerJeTopf = r.GegnerJeTopf,
        KombinationstabelleJson = r.KombinationstabelleJson,
        TopfrasterJson = r.TopfrasterJson,
        VorgegebeneAuslosungsregeln = [.. r.VorgegebeneAuslosungsregeln],
        VorgegebeneGruppenposition = r.VorgegebeneGruppenposition,
        GastgeberGruppen = [.. r.GastgeberGruppen],
        TitelverteidigerGruppe = r.TitelverteidigerGruppe,
        TabellenBereiche = [.. r.TabellenBereiche.OrderBy(b => b.PlatzVon)
            .Select(b => new TabellenBereichEingabe(b.PlatzVon, b.PlatzBis, b.Art, b.Bezeichnung))]
    };

    /// <summary>Eingabe zum Prüfen und Speichern; Angaben, die für die Rundenart nicht gelten, fallen zuletzt weg.</summary>
    public static TurnierRundeEingabe ZuEingabe(RundeZeile z, bool eingangUeberUebergangsregeln) => new TurnierRundeEingabe(
        Name: z.Name,
        Rundenart: z.Rundenart,
        EingangsMannschaftsanzahl: z.EingangsMannschaftsanzahl,
        AusgangsMannschaftsanzahl: z.AusgangsMannschaftsanzahl,
        RegelwerkId: z.Regelwerk.Wert?.Id,
        MitRueckspiel: z.MitRueckspiel,
        AuswaertstorRegelAktiv: z.AuswaertstorRegelAktiv,
        KonfigurationJson: new RundenKonfiguration(z.AnzahlSpieltage).ZuJson(),
        GruppenAnzahl: z.GruppenAnzahl,
        EingangUeberUebergangsregeln: eingangUeberUebergangsregeln,
        PaarungFestVorgegeben: z.PaarungFestVorgegeben,
        VorgegebeneAuslosungsart: z.VorgegebeneAuslosungsart.Wert,
        KombinationstabelleJson: z.KombinationstabelleJson,
        TopfrasterJson: z.TopfrasterJson,
        StandardRanglisteId: z.StandardRangliste.Wert,
        Topfregel: z.Topfregel,
        MeisterTopLaenderAnzahl: z.MeisterTopLaenderAnzahl,
        LaenderRanglisteId: z.LaenderRangliste.Wert,
        GegnerJeTopf: z.GegnerJeTopf,
        NeutralerSpielort: z.NeutralerSpielort,
        Ueberraschungsfaktor: z.Ueberraschungsfaktor,
        Spielbedeutung: z.Spielbedeutung,
        Punktevortrag: z.Punktevortrag,
        VorgegebeneAuslosungsregeln: z.VorgegebeneAuslosungsregeln,
        TabellenBereiche: z.TabellenBereiche,
        VorgegebeneGruppenposition: z.VorgegebeneGruppenposition,
        GastgeberGruppen: z.GastgeberGruppen,
        TitelverteidigerGruppe: z.TitelverteidigerGruppe).OhneUnwirksameAngaben();

    /// <summary>Nie gespeicherte Runde mit den Werten, die Übergangsprüfung und Vorschlag brauchen.</summary>
    public static TurnierRunde ZuBerechnung(RundeZeile z) => new()
    {
        Name = z.Name,
        Rundenart = z.Rundenart,
        EingangsMannschaftsanzahl = z.EingangsMannschaftsanzahl,
        AusgangsMannschaftsanzahl = z.AusgangsMannschaftsanzahl,
        GruppenAnzahl = z.GruppenAnzahl,
        Punktevortrag = z.Punktevortrag
    };
}
