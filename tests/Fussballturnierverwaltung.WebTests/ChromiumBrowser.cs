using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Playwright und ein headless Chromium, einmal je Testlauf (Assembly-Fixture, #796). Immer headless: In einem
/// verdeckten Browser-Fenster drosselt der Browser Timer, Messwerte und Wartezeiten wären verfälscht (Messfallstrick aus
/// dem Spike #789). Jeder Test bekommt über <see cref="BrowserSitzung"/> einen eigenen Kontext.</summary>
public sealed class ChromiumBrowser : IAsyncLifetime
{
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;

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
