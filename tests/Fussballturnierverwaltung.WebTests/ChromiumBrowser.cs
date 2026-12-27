using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Playwright und ein headless Chromium, einmal je Testlauf (Assembly-Fixture, #796). Immer headless: In einem
/// verdeckten Browser-Fenster drosselt der Browser Timer, Messwerte und Wartezeiten wären verfälscht (Messfallstrick aus
/// dem Spike #789). Jeder Test bekommt über <see cref="BrowserSitzung"/> einen eigenen Kontext.</summary>
public sealed class ChromiumBrowser : IAsyncLifetime
{
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;

    private string? _administrator;

    /// <summary>Cookies eines am Server angemeldeten Administrators (#658), einmal je Lauf per Einmal-Link geholt. Ohne
    /// Aufzeichnung: Der Link soll in keinem Beleg stehen.</summary>
    public async Task<string> AdministratorAsync(WebServer server)
    {
        if (_administrator is not null) return _administrator;
        await using var kontext = await Browser.NewContextAsync();
        var seite = await kontext.NewPageAsync();
        await seite.GotoAsync((await server.AdministratorLinkAsync()).AbsoluteUri);
        await Assertions.Expect(seite.GetByTestId("Hauptfenster")).ToBeVisibleAsync();
        return _administrator = await kontext.StorageStateAsync();
    }

    /// <summary>Nach „Abmelden“ als Administrator: Das beendet alle seine Anmeldungen, auch die gemerkte.</summary>
    public void AdministratorVergessen() => _administrator = null;

    public async ValueTask InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async ValueTask DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        _playwright?.Dispose();
    }
}
