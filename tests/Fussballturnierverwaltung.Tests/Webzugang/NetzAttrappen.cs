using System.Net;
using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>Ein Netz, das der Test umsteckt.</summary>
internal sealed class NetzwerkAttrappe : INetzwerk
{
    public static readonly Netzverbindung Zuhause =
        new("FRITZ!Box 7590", Netzkategorie.Privat, Verbindungsart.Wlan, IPAddress.Parse("192.168.1.20"), "AABBCC000001");

    public Netzverbindung? Verbindung { get; set; } = Zuhause;

    public Task<Netzverbindung?> VerwendetAsync() => Task.FromResult(Verbindung);

    public event EventHandler? Geaendert;

    public void Melden() => Geaendert?.Invoke(this, EventArgs.Empty);
}

internal sealed class FirewallAttrappe : IFirewall
{
    public bool Offen { get; set; } = true;

    /// <summary>Ob die Rückfrage nach Adminrechten bestätigt wird.</summary>
    public bool Bestaetigt { get; set; } = true;

    public int Gelesen { get; private set; }

    /// <summary>Bis dieser Task fertig ist, „liest“ die Firewall noch.</summary>
    public Task Antwort { get; set; } = Task.CompletedTask;

    public async Task<bool> LaesstDurchAsync(int port)
    {
        Gelesen++;
        await Antwort;
        return Offen;
    }

    public Task<bool> FreigebenAsync(int port)
    {
        Offen |= Bestaetigt;
        return Task.FromResult(Bestaetigt);
    }
}

internal sealed class AblageAttrappe : IZertifikatAblage
{
    public const string NAME = "turnier.example.org";

    public Zertifikatsstand Stand { get; set; } = new(NAME, "zertifikate", new DateTime(2027, 3, 14, 0, 0, 0, DateTimeKind.Local));

    public Zertifikatsstand Lesen() => Stand;
}

/// <summary>Eine Uhr, die nur der Test weiterstellt und deren Takt er selbst schlägt.</summary>
internal sealed class Netzuhr : TimeProvider
{
    private readonly List<Takter> _takte = [];

    public DateTimeOffset Jetzt { get; set; } = new(2027, 1, 12, 10, 0, 0, TimeSpan.Zero);

    public int LaufendeTakte => _takte.Count;

    public override DateTimeOffset GetUtcNow() => Jetzt;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var takt = new Takter(this, () => callback(state));
        _takte.Add(takt);
        return takt;
    }

    public void Takt()
    {
        foreach (var takt in _takte.ToList()) takt.Schlagen();
    }

    private sealed class Takter(Netzuhr uhr, Action schlagen) : ITimer
    {
        public void Schlagen() => schlagen();
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() => uhr._takte.Remove(this);
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
