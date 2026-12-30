using System.Net;
using System.Net.WebSockets;
using System.Text;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Betrieb;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#843 K6: Anfragen und offene Sitzungen sind je Gerät und insgesamt begrenzt. Die „Geräte“ sind verschiedene
/// Adressen auf diesem Rechner.</summary>
public sealed partial class WebZugriffTests
{
    private const HttpStatusCode ZU_VIELE = HttpStatusCode.TooManyRequests;

    [Fact]
    public async Task Anfragen_SindJeGeraetBegrenzt()
    {
        await using var server = await ServerStartenAsync(new() { AnfragenJeGeraetSpitze = 5, AnfragenJeGeraetJeSekunde = 1 });
        using var eines = new Geraet(Adresse(server), Quelle(2));
        using var anderes = new Geraet(Adresse(server), Quelle(3));

        var antworten = await AbrufenAsync(eines, 20);

        antworten.Take(5).Should().OnlyContain(a => a == HttpStatusCode.OK);
        antworten.Should().Contain(ZU_VIELE);
        (await anderes.HolenAsync("/anmelden")).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Anfragen_SindInsgesamtBegrenzt()
    {
        await using var server = await ServerStartenAsync(new() { AnfragenGesamtSpitze = 5, AnfragenGesamtJeSekunde = 1 });
        using var eines = new Geraet(Adresse(server), Quelle(2));
        using var anderes = new Geraet(Adresse(server), Quelle(3));
        (await AbrufenAsync(eines, 5)).Should().OnlyContain(a => a == HttpStatusCode.OK);

        (await AbrufenAsync(anderes, 3)).Should().Contain(ZU_VIELE);
    }

    [Fact]
    public async Task Sitzungen_SindJeGeraetBegrenzt_UndWerdenWiederFrei()
    {
        await using var server = await ServerStartenAsync(new() { SitzungenJeGeraet = 2 });
        using var eines = await AngemeldetAsync(server, 2);
        using var anderes = await AngemeldetAsync(server, 3);
        using var erste = await eines.SitzungOeffnenAsync();
        using var zweite = await eines.SitzungOeffnenAsync();

        using (var dritte = await eines.SitzungOeffnenAsync()) (await WirdGetrenntAsync(dritte)).Should().BeTrue();
        using var beimAnderen = await anderes.SitzungOeffnenAsync();
        (await BleibtOffenAsync(beimAnderen)).Should().BeTrue();

        await erste.CloseAsync(WebSocketCloseStatus.NormalClosure, null, Ct);
        // Der Server bemerkt das Ende einen Augenblick später
        await AbwartenBisAsync(async () =>
        {
            using var neue = await eines.SitzungOeffnenAsync();
            return await BleibtOffenAsync(neue);
        });
    }

    [Fact]
    public async Task Sitzungen_SindInsgesamtBegrenzt()
    {
        await using var server = await ServerStartenAsync(new() { SitzungenGesamt = 2 });
        using var eines = await AngemeldetAsync(server, 2);
        using var anderes = await AngemeldetAsync(server, 3);
        using var erste = await eines.SitzungOeffnenAsync();
        using var zweite = await eines.SitzungOeffnenAsync();

        using var dritte = await anderes.SitzungOeffnenAsync();

        (await WirdGetrenntAsync(dritte)).Should().BeTrue();
    }

    /// <summary>30 Geräte zugleich, jedes mit den Anfragen eines Seitenaufbaus samt Reserve (gemessen: höchstens 50) und
    /// zwei Tabs, dazu eines, das die längste Liste ganz durchrollt (gemessen: 640): keine Grenze greift.</summary>
    [Fact]
    public async Task DreissigGeraete_StossenBeiNormalerBedienungAnKeineGrenze()
    {
        const int ANFRAGEN_JE_GERAET = 100;
        const int LAENGSTE_LISTE = 700;
        var geraete = new List<Geraet>();
        var sitzungen = new List<ClientWebSocket>();
        try
        {
            for (int i = 0; i < 30; i++) geraete.Add(await AngemeldetAsync(_app, i + 2));

            var antworten = await Task.WhenAll(geraete.Select(g => AbrufenAsync(g, ANFRAGEN_JE_GERAET)));
            foreach (var geraet in geraete)
            {
                sitzungen.Add(await geraet.SitzungOeffnenAsync());
                sitzungen.Add(await geraet.SitzungOeffnenAsync());
            }

            antworten.SelectMany(a => a).Should().OnlyContain(a => a == HttpStatusCode.OK);
            (await AbrufenAsync(geraete[0], LAENGSTE_LISTE)).Should().OnlyContain(a => a == HttpStatusCode.OK);
            (await Task.WhenAll(sitzungen.Select(BleibtOffenAsync))).Should().OnlyContain(offen => offen);
        }
        finally
        {
            sitzungen.ForEach(s => s.Dispose());
            geraete.ForEach(g => g.Dispose());
        }
    }

    // ── Hilfen ─────────────────────────────────────

    private static Uri Adresse(WebApplication server) => new(server.Urls.First());

    private static IPAddress Quelle(int nummer) => new([127, 0, 0, (byte)nummer]);

    private async Task<Geraet> AngemeldetAsync(WebApplication server, int nummer)
    {
        var geraet = new Geraet(Adresse(server), Quelle(nummer));
        var link = server.Services.GetRequiredService<AdministratorLink>().Ausstellen(Adresse(server));
        (await geraet.SendenAsync("/administrator", link.Fragment[1..])).Should().Be("/");
        return geraet;
    }

    private static async Task<List<HttpStatusCode>> AbrufenAsync(Geraet geraet, int anzahl)
    {
        var antworten = new List<HttpStatusCode>(anzahl);
        for (int i = 0; i < anzahl; i++) antworten.Add((await geraet.HolenAsync("/anmelden")).Status);
        return antworten;
    }

    private static async Task<bool> WirdGetrenntAsync(ClientWebSocket sitzung) =>
        await GetrenntInnerhalbAsync(sitzung, TimeSpan.FromSeconds(10));

    private static async Task<bool> BleibtOffenAsync(ClientWebSocket sitzung) =>
        !await GetrenntInnerhalbAsync(sitzung, TimeSpan.FromSeconds(1));

    private static async Task<bool> GetrenntInnerhalbAsync(ClientWebSocket sitzung, TimeSpan frist)
    {
        var trennung = TrennungAbwartenAsync(sitzung);
        return await Task.WhenAny(trennung, Task.Delay(frist, Ct)) == trennung;
    }

    // Ohne Abbruch lesen: Ein abgebrochenes Lesen trennte die Verbindung selbst. Vor dem Ende schickt der Hub noch seine
    // eigene Abschiedsnachricht.
    private static async Task TrennungAbwartenAsync(ClientWebSocket sitzung)
    {
        try
        {
            var art = WebSocketMessageType.Binary;
            while (art != WebSocketMessageType.Close)
                art = (await sitzung.ReceiveAsync(new byte[256], CancellationToken.None)).MessageType;
        }
        catch (WebSocketException)
        {
            // Getrennt ohne Abschied
        }
        catch (ObjectDisposedException)
        {
            // Der Test ist schon fertig
        }
    }

    private static async Task AbwartenBisAsync(Func<Task<bool>> erfuellt)
    {
        for (int versuch = 0; versuch < 10; versuch++)
        {
            if (await erfuellt()) return;
            await Task.Delay(200, Ct);
        }
        (await erfuellt()).Should().BeTrue();
    }

    private sealed partial class Geraet
    {
        /// <summary>Öffnet die Verbindung, die ein Tab zum Server hält, und wartet auf dessen Antwort zum Anfang.</summary>
        public async Task<ClientWebSocket> SitzungOeffnenAsync()
        {
            var sitzung = new ClientWebSocket();
            sitzung.Options.SetRequestHeader("Origin", _adresse.GetLeftPart(UriPartial.Authority));
            await sitzung.ConnectAsync(new UriBuilder(_adresse) { Scheme = "ws", Path = "/_blazor" }.Uri, Client, Ct);
            await sitzung.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"blazorpack\",\"version\":1}\u001e"),
                WebSocketMessageType.Text, endOfMessage: true, Ct);
            await sitzung.ReceiveAsync(new byte[256], Ct);
            return sitzung;
        }
    }
}
