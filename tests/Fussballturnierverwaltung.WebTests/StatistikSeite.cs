using System.Text.Json;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf den Reiter „Statistik“ der Seite Turnierdurchführung (#806) für die Szenarien und die Messung. Nur
/// Suchen und Bedienen. Das Verlaufsdiagramm ist ein SVG: Seine Klickziele liegen übereinander, darum werden sie über
/// Koordinaten getroffen und über <c>elementFromPoint</c> bestimmt.</summary>
public sealed class StatistikSeite(IPage seite)
{
    private const string DIAGRAMM = "[data-testid='Tabellenverlauf.Diagramm']";

    public ILocator Reiter => seite.GetByTestId("Turnierdurchfuehrung.Reiter.Statistik");

    public ILocator Titel => seite.Locator("[id='Statistik.Titel']");

    public ILocator Inhalt => seite.Locator(".statistik-inhalt");

    public ILocator Fehler => seite.GetByTestId("Statistik.Fehler");

    public ILocator Auswertungen => seite.GetByTestId("Statistik.Auswertungen").GetByRole(AriaRole.Option);

    /// <summary>Das Auswahlfeld, das schmal die Liste ersetzt.</summary>
    public ILocator Auswertungswahl => seite.GetByTestId("Statistik.Auswertungswahl");

    public ILocator Zeilen => seite.GetByTestId("Statistik.Zeile");

    public ILocator Mannschaftswahl => seite.GetByTestId("Statistik.Mannschaftswahl");

    public ILocator Kopf => seite.GetByTestId("Statistik.Kopf");

    public ILocator VerlaufOeffnen => seite.GetByTestId("Statistik.VerlaufOeffnen");

    public ILocator Diagramm => seite.GetByTestId("Tabellenverlauf.Diagramm");

    public ILocator Hervorheben => seite.GetByTestId("Tabellenverlauf.Hervorheben");

    public ILocator Hervorhebungen => seite.GetByTestId("Tabellenverlauf.Hervorhebung");

    public ILocator Stand => seite.GetByTestId("Tabellenverlauf.Stand").Locator("option:checked");

    public ILocator Spalte(int spieltag) => Diagramm.Locator($"rect.verlauf-spalte[data-spieltag='{spieltag}']");

    public ILocator GewaehlteSpalten => Diagramm.Locator("rect.verlauf-spalte[data-status='gewaehlt']");

    public async Task OeffnenAsync()
    {
        await Reiter.ClickAsync();
        await Expect(Reiter).ToHaveAttributeAsync("aria-selected", "true");
        await BereitAsync();
    }

    public async Task AuswertungWaehlenAsync(string titel)
    {
        await Auswertungen.Filter(new LocatorFilterOptions
        {
            Has = seite.Locator(".statistik-titel-eintrag").GetByText(titel, new LocatorGetByTextOptions { Exact = true }),
        }).ClickAsync();
        await Expect(Titel).ToHaveTextAsync(titel);
        await BereitAsync();
    }

    public Task BereitAsync() => new AuslosungSeite(seite).BereitAsync();

    /// <summary>Klickt in die Spalte des Spieltags an eine Stelle, an der weder Linie noch Beschriftung darüber liegt.</summary>
    public async Task SpaltenklickAsync(int spieltag)
    {
        var ort = await seite.EvaluateAsync<JsonElement>(
            """
            ([diagramm, spieltag]) => {
                const spalte = document.querySelector(`${diagramm} rect.verlauf-spalte[data-spieltag='${spieltag}']`);
                spalte.scrollIntoView({ block: 'center', inline: 'center' });
                const r = spalte.getBoundingClientRect(), x = r.left + r.width / 2;
                for (let y = r.top + 2; y < r.bottom; y += 3)
                    if (document.elementFromPoint(x, y) === spalte) return { x, y };
                return null;
            }
            """, new object[] { DIAGRAMM, spieltag });
        await seite.Mouse.ClickAsync(ort.GetProperty("x").GetSingle(), ort.GetProperty("y").GetSingle());
    }

    /// <summary>Klickt auf ein Linienstück zwischen zwei Spieltagen, an dem eine noch nicht hervorgehobene Linie obenauf
    /// liegt, und liefert den Namen ihrer Mannschaft.</summary>
    public async Task<string> LinienklickAsync()
    {
        // Das Diagramm kommt erst, wenn der Browser seine Breite gemeldet hat: sonst ist das SVG noch nicht da
        await Expect(Diagramm.Locator("polyline.verlauf-treffer").First).ToBeAttachedAsync();
        var ziel = await seite.EvaluateAsync<JsonElement>(
            """
            diagramm => {
                const svg = document.querySelector(`${diagramm} svg`);
                svg.scrollIntoView({ block: 'center' });
                const box = svg.getBoundingClientRect();
                for (const linie of svg.querySelectorAll('polyline.verlauf-treffer')) {
                    const punkte = linie.points;
                    for (let i = 0; i + 1 < punkte.numberOfItems; i++) {
                        const a = punkte.getItem(i), b = punkte.getItem(i + 1);
                        const x = box.left + (a.x + b.x) / 2, y = box.top + (a.y + b.y) / 2;
                        const oben = document.elementFromPoint(x, y);
                        const hinweis = oben?.querySelector?.('title')?.textContent ?? '';
                        if (oben?.classList.contains('verlauf-treffer') && hinweis.endsWith('Hervorheben'))
                            return { x, y, name: hinweis.split(' – ')[0] };
                    }
                }
                return null;
            }
            """, DIAGRAMM);
        await seite.Mouse.ClickAsync(ziel.GetProperty("x").GetSingle(), ziel.GetProperty("y").GetSingle());
        return ziel.GetProperty("name").GetString()!;
    }

    /// <summary>Der Platz jeder hervorgehobenen Mannschaft am Spieltag, abgelesen an der Lage ihres Punkts zur
    /// Platzachse.</summary>
    public Task<Dictionary<string, string>> PlaetzeImDiagrammAsync(int spieltag) => seite.EvaluateAsync<Dictionary<string, string>>(
        """
        ([diagramm, spieltag]) => {
            const svg = document.querySelector(`${diagramm} svg`);
            const achse = [...svg.querySelectorAll("text.verlauf-achse[text-anchor='end']")]
                .map(t => ({ y: Number(t.getAttribute('y')) - 4, platz: t.textContent }));
            return Object.fromEntries([...svg.querySelectorAll(`circle.verlauf-punkt[data-spieltag='${spieltag}']`)]
                .map(punkt => [
                    punkt.querySelector('title').textContent.split('\n')[0],
                    achse.find(marke => Math.abs(marke.y - Number(punkt.getAttribute('cy'))) < 0.5)?.platz ?? '?'
                ]));
        }
        """, new object[] { DIAGRAMM, spieltag });

    /// <summary>Um so viele Pixel ragt die ganze Seite waagerecht über das Fenster hinaus.</summary>
    public Task<int> SeitenUeberstandAsync() =>
        seite.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

    /// <summary>Um so viele Pixel ist der Inhalt des Elements breiter als sein sichtbarer Ausschnitt.</summary>
    public static Task<int> UeberstandAsync(ILocator element) => element.EvaluateAsync<int>("e => e.scrollWidth - e.clientWidth");
}
