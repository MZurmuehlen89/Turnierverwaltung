using Microsoft.AspNetCore.SignalR;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Begrenzt die gleichzeitig offenen Sitzungen je Gerät und insgesamt (#843 K6). Eine Verbindung zum
/// Blazor-Hub trägt höchstens eine Sitzung; die überzählige wird sofort getrennt. Einmal je Server.</summary>
public sealed class SitzungsGrenze(Anfragegrenzen grenzen, ILogger<SitzungsGrenze> logger) : IHubFilter
{
    private const string BELEGT = "SitzungsGrenze.Belegt";

    private readonly Dictionary<string, int> _jeGeraet = [];
    private readonly Lock _sperre = new();
    private int _gesamt;

    public async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        var geraet = Anfragegrenzen.Geraet(context.Context.GetHttpContext());
        if (!Belegen(geraet))
        {
            logger.LogWarning("Zu viele offene Sitzungen, eine weitere von {Geraet} wird getrennt.", geraet);
            context.Context.Abort();
            return;
        }
        context.Context.Items[BELEGT] = geraet;
        await next(context);
    }

    public Task OnDisconnectedAsync(
        HubLifetimeContext context, Exception? exception, Func<HubLifetimeContext, Exception?, Task> next)
    {
        // Auch für getrennte Verbindungen aufgerufen: nur freigeben, was belegt war
        if (context.Context.Items.TryGetValue(BELEGT, out var geraet)) Freigeben((string)geraet!);
        return next(context, exception);
    }

    private bool Belegen(string geraet)
    {
        lock (_sperre)
        {
            var bisher = _jeGeraet.GetValueOrDefault(geraet);
            if (_gesamt >= grenzen.SitzungenGesamt || bisher >= grenzen.SitzungenJeGeraet) return false;
            _jeGeraet[geraet] = bisher + 1;
            _gesamt++;
            return true;
        }
    }

    private void Freigeben(string geraet)
    {
        lock (_sperre)
        {
            _gesamt--;
            if (--_jeGeraet[geraet] == 0) _jeGeraet.Remove(geraet);
        }
    }
}
