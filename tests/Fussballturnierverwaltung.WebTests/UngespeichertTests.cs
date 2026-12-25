using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ungespeicherte Änderungen (#796, K3 a und b = #611 K3): Beim Menüwechsel fragt die App nach, und Neuladen und
/// Zurück lösen den <c>beforeunload</c>-Dialog des Browsers aus, solange etwas ungespeichert ist, danach nicht mehr.</summary>
public sealed class UngespeichertTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _sitzung = null!;
    private RegelwerkeSeite _seite = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new RegelwerkeSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    // ── a) Menüwechsel ─────────────────────────────────────

    [Fact]
    public async Task Menuewechsel_FragtNach_AbbrechenBehaeltDieEingabe_VerwerfenWechseltDieSeite()
    {
        var name = RegelwerkeSeite.EindeutigerName();
        await _seite.NeuMitNamenAsync(name);

        await _seite.Menueeintrag.ClickAsync();
        var rueckfrage = Seite.GetByTestId("Dialog");
        await Expect(rueckfrage).ToBeVisibleAsync();
        await Expect(Seite.GetByText("Es gibt ungespeicherte Änderungen. Speichern, Verwerfen oder Abbrechen?")).ToBeVisibleAsync();

        // Abbrechen: bleibt auf der Seite, die Eingabe steht noch da
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(rueckfrage).ToHaveCountAsync(0);
        await Expect(_seite.Name).ToHaveValueAsync(name);
        await Expect(_seite.UngespeichertAnzeige).ToBeVisibleAsync();

        // Verwerfen: die Seite wird neu geöffnet, das Formular ist leer, nichts ist ungespeichert
        await _seite.Menueeintrag.ClickAsync();
        await Expect(rueckfrage).ToBeVisibleAsync();
        await Seite.GetByTestId("Dialog.Sekundaer").ClickAsync();
        await Expect(rueckfrage).ToHaveCountAsync(0);
        await Expect(_seite.Name).ToHaveCountAsync(0);
        await Expect(Seite.GetByText("Regelwerk auswählen oder „Neu“ in der Befehlsleiste klicken.")).ToBeVisibleAsync();
        await Expect(_seite.UngespeichertAnzeige).ToHaveCountAsync(0);
    }

    // ── Hinweis im Kopf (#811) ─────────────────────────────

    /// <summary>Der Hinweis braucht keinen Platz in der Kopfzeile: Mit ihm ist der Kopf genauso hoch wie ohne (sonst
    /// spränge der Inhalt mitten im Tippen), und er verdeckt keinen Knopf. Mehrere Breiten, weil der Umbruch nur dort
    /// auftritt, wo die Zeile gerade noch passt.</summary>
    [Fact]
    public async Task UngespeichertHinweis_AendertDieKopfhoeheNicht_UndVerdecktKeinenKnopf()
    {
        await _seite.NeuMitNamenAsync(RegelwerkeSeite.EindeutigerName());
        await Expect(_seite.UngespeichertAnzeige).ToHaveTextAsync("● Ungespeicherte Änderungen");

        var fehler = new List<string>();
        for (var breite = 600; breite <= 1100; breite += 20)
        {
            await Seite.SetViewportSizeAsync(breite, 800);
            var befund = await _seite.UngespeichertAnzeige.EvaluateAsync<string>("""
                hinweis => {
                    const kopf = hinweis.closest('header');
                    const mit = kopf.offsetHeight;
                    hinweis.style.display = 'none';
                    const ohne = kopf.offsetHeight;
                    hinweis.style.display = '';
                    const h = hinweis.getBoundingClientRect();
                    const verdeckt = [...kopf.querySelectorAll('button')].some(k => {
                        const r = k.getBoundingClientRect();
                        return r.left < h.right && h.left < r.right && r.top < h.bottom && h.top < r.bottom;
                    });
                    return (mit !== ohne ? `Höhe ${ohne} -> ${mit}; ` : '') + (verdeckt ? 'verdeckt einen Knopf' : '');
                }
                """);
            if (befund.Length > 0) fehler.Add($"{breite} px: {befund}");
        }
        Assert.Empty(fehler);
    }

    // ── b) Neuladen und Zurück ─────────────────────────────

    [Fact]
    public async Task Neuladen_BeiUngespeicherterAenderung_LoestBeforeunloadAus_NachSpeichernNicht()
    {
        await _seite.NeuMitNamenAsync(RegelwerkeSeite.EindeutigerName());
        await SchutzAktivAsync(true);

        await VerlassenWirdVomBrowserAbgefragtAsync(() => Seite.EvaluateAsync("() => location.reload()"));
        await Expect(_seite.Name).ToBeVisibleAsync();

        await _seite.Speichern.ClickAsync();
        await Expect(_seite.UngespeichertAnzeige).ToHaveCountAsync(0);
        await SchutzAktivAsync(false);
        var dialoge = DialogeAufzeichnen();
        await Seite.ReloadAsync();
        await Expect(Seite.GetByTestId("Hauptfenster")).ToBeVisibleAsync();
        Assert.Empty(dialoge);
    }

    [Fact]
    public async Task Zurueck_BeiUngespeicherterAenderung_LoestBeforeunloadAus_NachSpeichernNicht()
    {
        await _seite.NeuMitNamenAsync(RegelwerkeSeite.EindeutigerName());
        await SchutzAktivAsync(true);

        // Die Vorgeschichte hat eine Seite davor (about:blank, vor dem ersten Aufruf der App)
        await VerlassenWirdVomBrowserAbgefragtAsync(() => Seite.EvaluateAsync("() => history.back()"));
        await Expect(_seite.Name).ToBeVisibleAsync();

        await _seite.Speichern.ClickAsync();
        await Expect(_seite.UngespeichertAnzeige).ToHaveCountAsync(0);
        await SchutzAktivAsync(false);
        var dialoge = DialogeAufzeichnen();
        await Seite.GoBackAsync();
        await Expect(Seite).ToHaveURLAsync("about:blank");
        Assert.Empty(dialoge);
    }

    /// <summary>Löst das Verlassen aus und prüft, dass der Browser mit seinem <c>beforeunload</c>-Dialog nachfragt. Der
    /// Dialog wird ausdrücklich abgelehnt („Bleiben“); ohne Antwort wartet der Browser weiter. Der Auslöser läuft über
    /// JavaScript, weil ein abgelehntes <c>ReloadAsync</c>/<c>GoBackAsync</c> bis zum Zeitlimit hängt.</summary>
    private async Task VerlassenWirdVomBrowserAbgefragtAsync(Func<Task> ausloeser)
    {
        var erschienen = new TaskCompletionSource<IDialog>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Merken(object? _, IDialog dialog) => erschienen.TrySetResult(dialog);
        Seite.Dialog += Merken;
        try
        {
            // Nicht abwarten: Das Skript kehrt erst zurück, wenn der Dialog beantwortet ist
            var ausgeloest = ausloeser();
            var dialog = await erschienen.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(DialogType.BeforeUnload, dialog.Type);
            await dialog.DismissAsync();
            await ausgeloest.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            Seite.Dialog -= Merken;
        }
    }

    /// <summary>Hält alle weiteren Dialoge fest und lässt sie zu, damit ein unerwarteter Dialog schnell rot wird statt
    /// bis zum Zeitlimit zu warten.</summary>
    private List<string> DialogeAufzeichnen()
    {
        var dialoge = new List<string>();
        Seite.Dialog += async (_, dialog) =>
        {
            dialoge.Add(dialog.Type);
            await dialog.AcceptAsync();
        };
        return dialoge;
    }

    /// <summary>Wartet, bis die Seite das Verlassen schützt (<c>beforeunload</c> hat einen Abnehmer, der es verhindert)
    /// oder nicht. Das Sperren kommt erst nach dem Zeichnen über JavaScript an: Ohne diese Wartezeit stieße der Test
    /// Neuladen an, bevor der Schutz steht.</summary>
    private Task SchutzAktivAsync(bool aktiv) => Seite.WaitForFunctionAsync(
        "aktiv => { const e = new Event('beforeunload', { cancelable: true }); window.dispatchEvent(e); return e.defaultPrevented === aktiv; }",
        aktiv, new PageWaitForFunctionOptions { Timeout = 5000 });
}
