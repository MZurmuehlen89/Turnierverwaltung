namespace Fussballturnierverwaltung.Application.Webzugang;

/// <summary>Solange Name und Zertifikat in der App nicht eingerichtet werden können, bleibt die Freigabe gesperrt, auch in
/// ausgelieferten Ständen (#843, K11).</summary>
public sealed record Freigabesperre(bool Aktiv);

/// <summary>Die Freigabe des Web-Zugangs im eigenen Netz (#843): prüft, was fehlt, startet den Server mit der Freigabe neu
/// und beendet sie, sobald der PC in einem anderen oder öffentlichen Netz ist. Sie gilt bis zum Programmende und wird
/// nicht gespeichert. Einmal je Programm und nur vom Oberflächen-Thread aus benutzen.</summary>
public sealed class Netzfreigabe : IDisposable
{
    private static readonly TimeSpan _pruefabstand = TimeSpan.FromSeconds(3);

    /// <summary>So lange darf das Netz fehlen oder unklar sein, etwa beim Wechsel zwischen Kabel und WLAN.</summary>
    private static readonly TimeSpan _bedenkzeit = TimeSpan.FromSeconds(10);

    private readonly WebZugang _zugang;
    private readonly INetzwerk _netzwerk;
    private readonly Freigabevoraussetzungen _voraussetzungen;
    private readonly TimeProvider _zeit;
    private readonly Freigabesperre _sperre;
    private SynchronizationContext? _kontext;
    private ITimer? _wache;
    private DateTimeOffset? _unklarSeit;
    private Netzverbindung? _freigegeben;
    private object? _einschalten; // das laufende Einschalten; Ausschalten nimmt es zurück

    public Netzfreigabe(WebZugang zugang, INetzwerk netzwerk, Freigabevoraussetzungen voraussetzungen,
        TimeProvider zeit, Freigabesperre sperre)
    {
        (_zugang, _netzwerk, _voraussetzungen, _zeit, _sperre) = (zugang, netzwerk, voraussetzungen, zeit, sperre);
        _netzwerk.Geaendert += NetzGeaendert;
        _zugang.Geaendert += ZugangGeaendert;
    }

    public event EventHandler? Geaendert;

    public bool IstGesperrt => _sperre.Aktiv;
    public bool IstFreigegeben => _freigegeben is not null;

    /// <summary>Die Stellung des Schalters: freigegeben oder gerade dabei.</summary>
    public bool IstEingeschaltet => IstFreigegeben || _einschalten is not null;
    public Zertifikatsstand Zertifikat => _voraussetzungen.Zertifikat;
    public Netzverbindung? Verbindung { get; private set; }

    /// <summary>Unter dieser Adresse erreichen andere Geräte den Server; <c>null</c>, solange er es nicht tut.</summary>
    public Uri? Adresse => _zugang.Netzadresse;

    /// <summary>Warum die Freigabe von sich aus endete oder nicht startete.</summary>
    public string? Meldung { get; private set; }

    /// <summary>Gültig nach <see cref="PruefenAsync"/>.</summary>
    public IReadOnlyList<Hindernis> Hindernisse => _voraussetzungen.Hindernisse(Verbindung);

    /// <summary>Alles neu lesen: Zertifikat, Firewall und Netz.</summary>
    public async Task PruefenAsync()
    {
        _kontext = SynchronizationContext.Current ?? _kontext;
        if (IstGesperrt) return;
        await _voraussetzungen.LesenAsync();
        await NetzPruefenAsync();
    }

    /// <summary>Nur das Netz: beendet die Freigabe oder zieht sie auf die neue Adresse um.</summary>
    public async Task NetzPruefenAsync()
    {
        var jetzt = await _netzwerk.VerwendetAsync();
        Verbindung = jetzt;
        if (_freigegeben is { } frei) await AbgleichenAsync(frei, jetzt);
        Melden();
    }

    /// <summary>Gibt frei, wenn der Web-Zugang läuft und nichts fehlt. Wer während der Prüfung ausschaltet, bekommt keine
    /// Freigabe.</summary>
    public async Task EinschaltenAsync()
    {
        if (IstGesperrt || IstEingeschaltet || !_zugang.IstEingeschaltet) return;
        var wunsch = _einschalten = new object();
        try
        {
            Melden();
            await PruefenAsync();
            if (_einschalten != wunsch || !_zugang.IstEingeschaltet) return;
            if (Hindernisse.Count > 0 || Verbindung is not { } verbindung) return;
            Meldung = null;
            await StartenAsync(verbindung);
        }
        finally
        {
            if (_einschalten == wunsch) _einschalten = null;
            Melden();
        }
    }

    public Task AusschaltenAsync()
    {
        _einschalten = null;
        Meldung = null;
        return BeendenAsync();
    }

    public async Task FirewallFreigebenAsync()
    {
        if (IstGesperrt) return;
        await _voraussetzungen.FirewallFreigebenAsync();
        await PruefenAsync();
    }

    public void Dispose()
    {
        _netzwerk.Geaendert -= NetzGeaendert;
        _zugang.Geaendert -= ZugangGeaendert;
        _wache?.Dispose();
    }

    private async Task StartenAsync(Netzverbindung verbindung)
    {
        _freigegeben = verbindung;
        _unklarSeit = null;
        _wache ??= _zeit.CreateTimer(_ => ImKontext(NetzPruefenAsync), null, _pruefabstand, _pruefabstand);
        var ursache = await _zugang.FreigebenAsync(
            new Netzzugang(Zertifikat.Name!, verbindung.Adresse, Netzzugang.STANDARDPORT, Zertifikat.Ordner));
        if (ursache is not null)
        {
            Verwerfen();
            Meldung = $"Die Freigabe startet nicht: {ursache}";
        }
        Melden();
    }

    private async Task AbgleichenAsync(Netzverbindung frei, Netzverbindung? jetzt)
    {
        if (IstUnklar(frei, jetzt))
        {
            _unklarSeit ??= _zeit.GetUtcNow();
            if (_zeit.GetUtcNow() - _unklarSeit >= _bedenkzeit)
                await BeendenMitAsync("Die Freigabe ist beendet, weil der PC mit keinem Netz mehr verbunden ist.");
            return;
        }
        _unklarSeit = null;
        if (Abbruchgrund(frei, jetzt!) is { } grund) await BeendenMitAsync(grund);
        else if (!jetzt!.Adresse.Equals(frei.Adresse)) await StartenAsync(jetzt);
        else _freigegeben = jetzt;
    }

    // Ohne Netz, oder der Router einer neuen Adresse nennt sich (noch) nicht
    private static bool IstUnklar(Netzverbindung frei, Netzverbindung? jetzt) =>
        jetzt is null || (frei.Router is not null && jetzt.Router is null && !jetzt.Adresse.Equals(frei.Adresse));

    private static string? Abbruchgrund(Netzverbindung frei, Netzverbindung jetzt)
    {
        if (!IstDasselbeNetz(frei, jetzt))
            return $"Die Freigabe ist beendet, weil der PC jetzt mit einem anderen Netz verbunden ist: „{jetzt.Netzname}“.";
        return jetzt.Kategorie == Netzkategorie.Privat
            ? null
            : $"Die Freigabe ist beendet, weil Windows „{jetzt.Netzname}“ jetzt nicht mehr als privates Netz behandelt.";
    }

    // Derselbe Router, auch über Kabel statt WLAN; nennt er sich nicht, zählen Adresse und Netzname
    private static bool IstDasselbeNetz(Netzverbindung frei, Netzverbindung jetzt) =>
        frei.Router is not null && jetzt.Router is not null
            ? frei.Router == jetzt.Router
            : jetzt.Adresse.Equals(frei.Adresse) && jetzt.Netzname == frei.Netzname;

    private Task BeendenMitAsync(string grund)
    {
        Meldung = grund;
        return BeendenAsync();
    }

    private async Task BeendenAsync()
    {
        if (!IstFreigegeben) return;
        Verwerfen();
        await _zugang.FreigebenAsync(null);
        Melden();
    }

    private void Verwerfen()
    {
        _freigegeben = null;
        _wache?.Dispose();
        _wache = null;
    }

    // Der Web-Zugang wurde ausgeschaltet oder sein Server hat sich beendet: Damit ist auch die Freigabe vorbei
    private void ZugangGeaendert(object? quelle, EventArgs e)
    {
        if (IstFreigegeben && _zugang.Netz is null) Verwerfen();
        Melden();
    }

    private void NetzGeaendert(object? quelle, EventArgs e)
    {
        if (_kontext is not null) ImKontext(IstFreigegeben ? NetzPruefenAsync : PruefenAsync);
    }

    private void ImKontext(Func<Task> aufgabe)
    {
        if (_kontext is null) _ = aufgabe();
        else _kontext.Post(_ => aufgabe(), null);
    }

    private void Melden() => Geaendert?.Invoke(this, EventArgs.Empty);
}
