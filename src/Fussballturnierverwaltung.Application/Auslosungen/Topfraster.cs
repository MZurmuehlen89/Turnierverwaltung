using System.Text.Json;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Typisierter Zugriff auf <see cref="TurnierRunde.TopfrasterJson"/> (#468): welche Platzhalter in welchem
/// Lostopf liegen, wenn das Reglement das Raster vorgibt (UEFA-Playoff: 9/10 gegen 23/24 usw.). Je zwei Töpfe bilden
/// ein Topfpaar; zuerst der gesetzte Topf, damit „Heimrecht nach Setzliste“ wirkt.</summary>
public sealed record Topfraster(IReadOnlyList<IReadOnlyList<string>> Toepfe)
{
    private static readonly JsonSerializerOptions _optionen = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static Topfraster? AusJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<Topfraster>(json, _optionen);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string ZuJson() => JsonSerializer.Serialize(this, _optionen);

    /// <summary>Das Raster, das eine Auslosung der Art <paramref name="art"/> in <paramref name="runde"/> vorbelegt —
    /// <c>null</c> ohne Raster, bei einer Art ohne Topfpaare oder wenn die Runde inzwischen eine andere Teilnehmerzahl
    /// hat, als das Raster Plätze nennt.</summary>
    public static Topfraster? Wirksam(TurnierRunde? runde, Auslosungsart art)
    {
        if (art is not (Auslosungsart.NachToepfen or Auslosungsart.Manuell)) return null;
        var raster = AusJson(runde?.TopfrasterJson);
        return raster?.Toepfe is { Count: > 0 } toepfe && toepfe.Sum(t => t.Count) == runde!.EingangsMannschaftsanzahl
            ? raster
            : null;
    }

    /// <summary>Ersetzt den Inhalt der Lostöpfe durch das Raster; fehlende Töpfe werden angelegt, überzählige
    /// entfernt. Speichert nicht — das übernimmt der Aufrufer.</summary>
    public void EinlegenIn(Auslosung auslosung)
    {
        var vorhandene = auslosung.Lostoepfe.OrderBy(l => l.Reihenfolge).ToList();
        foreach (var ueberzaehlig in vorhandene.Skip(Toepfe.Count))
            auslosung.Lostoepfe.Remove(ueberzaehlig);

        for (int i = 0; i < Toepfe.Count; i++)
        {
            var topf = i < vorhandene.Count ? vorhandene[i] : TopfAnlegen(auslosung, i + 1);
            topf.Eintraege.Clear();
            foreach (string platzhalter in Toepfe[i])
                topf.Eintraege.Add(new LostopfEintrag { LostopfId = topf.Id, PlatzhalterName = platzhalter });
        }
    }

    private static Lostopf TopfAnlegen(Auslosung auslosung, int nr)
    {
        var topf = new Lostopf { AuslosungId = auslosung.Id, Name = $"Topf {nr}", Reihenfolge = nr };
        auslosung.Lostoepfe.Add(topf);
        return topf;
    }
}
