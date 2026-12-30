using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Abschnitt „Im Netzwerk freigeben“ der Seite „Web-Zugang“ (#843). Den Zustand hält <see cref="Netzfreigabe"/>,
/// weil die Freigabe auch ohne die Seite gilt. Die Ansicht ruft <see cref="PruefenAsync"/> beim Öffnen, bei
/// Fensterfokus und regelmäßig, solange sie offen ist.</summary>
public sealed class NetzfreigabeViewModel : ViewModelBase, IDisposable
{
    private const string ANMELDESEITE = "anmelden";

    private readonly Netzfreigabe _freigabe;
    private readonly WebZugang _zugang;
    private bool _geprueft;
    private Uri? _qrAdresse;
    private byte[]? _qrPng;
    private object? _angezeigt;

    public NetzfreigabeViewModel(Netzfreigabe freigabe, WebZugang zugang)
    {
        _freigabe = freigabe;
        _zugang = zugang;
        _freigabe.Geaendert += AllesMelden;
        FirewallFreigebenBefehl = new AsyncRelayCommand(_freigabe.FirewallFreigebenAsync);
    }

    public IAsyncRelayCommand FirewallFreigebenBefehl { get; }

    public string Beschreibung => _freigabe.IstGesperrt
        ? "Noch nicht verfügbar."
        : "Für Handys und andere Geräte am selben Router, bis du das Programm beendest.";

    public bool Freigegeben
    {
        get => _freigabe.IstEingeschaltet;
        set
        {
            // Der Schalter meldet auch die Stellung zurück, die er gerade erst bekommen hat
            if (value != _freigabe.IstEingeschaltet)
                _ = value ? _freigabe.EinschaltenAsync() : _freigabe.AusschaltenAsync();
        }
    }

    public bool Bedienbar => Freigegeben || (ZeigtStand && Hindernisse.Count == 0);

    public bool HatHindernisse => ZeigtStand && !_freigabe.IstFreigegeben && Hindernisse.Count > 0;
    public bool NameFehlt => Fehlt(Hindernis.NameUndZertifikatFehlen);
    public bool ZertifikatAbgelaufen => Fehlt(Hindernis.ZertifikatAbgelaufen);
    public bool KeinNetz => Fehlt(Hindernis.KeinNetz);
    public bool NetzNichtPrivat => Fehlt(Hindernis.NetzNichtPrivat);
    public bool FirewallSperrt => Fehlt(Hindernis.FirewallSperrt);

    public string? ZertifikatText => _freigabe.Zertifikat.GueltigBis is { } bis
        ? $"Das Zertifikat ist am {bis.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} abgelaufen."
        : null;

    public string? NetzartText => _freigabe.Verbindung is { } netz
        ? $"Windows behandelt „{netz.Netzname}“ als {(netz.Kategorie == Netzkategorie.Domaene ? "Firmennetz" : "öffentliches Netz")}."
        : null;

    /// <summary>Die Adresse für andere Geräte oder <c>null</c>.</summary>
    public string? Adresse => _freigabe.Adresse?.GetLeftPart(UriPartial.Authority);

    public bool IstErreichbar => _freigabe.Adresse is not null;

    /// <summary>QR-Code der Anmeldeseite.</summary>
    public byte[]? QrPng => _qrPng;

    /// <summary>Womit der PC verbunden ist, solange das Netz taugt.</summary>
    public string? Netz => ZeigtStand && _freigabe.Verbindung is { Kategorie: Netzkategorie.Privat } netz
        ? $"Netz: {netz.Netzname} ({(netz.Art == Verbindungsart.Wlan ? "WLAN" : "Kabel")})"
        : null;

    /// <summary>Warum die Freigabe von sich aus endete oder nicht startete.</summary>
    public string? Meldung => _freigabe.Meldung;

    public bool ZeigtInhalt => HatHindernisse || IstErreichbar || Netz is not null;

    public async Task PruefenAsync()
    {
        await _freigabe.PruefenAsync();
        _geprueft = true;
        MeldenWennGeaendert();
    }

    public void Dispose() => _freigabe.Geaendert -= AllesMelden;

    // Vor der ersten Prüfung ist nichts bekannt, gesperrt gibt es nichts zu erledigen
    private bool ZeigtStand => _geprueft && !_freigabe.IstGesperrt && _zugang.IstEingeschaltet;

    private IReadOnlyList<Hindernis> Hindernisse => _freigabe.Hindernisse;

    private bool Fehlt(Hindernis hindernis) => HatHindernisse && Hindernisse.Contains(hindernis);

    private void AllesMelden(object? sender, EventArgs e) => MeldenWennGeaendert();

    // Die Prüfungen laufen alle paar Sekunden: Jede Meldung baute den QR-Code neu, er flackerte
    private void MeldenWennGeaendert()
    {
        QrErneuern();
        var anzeige = (Freigegeben, Bedienbar, HatHindernisse, string.Join(' ', Hindernisse), ZertifikatText,
            NetzartText, Netz, Meldung, Adresse);
        if (anzeige.Equals(_angezeigt)) return;
        _angezeigt = anzeige;
        OnPropertyChanged(string.Empty);
    }

    // Nur bei neuer Adresse ein neues Bild
    private void QrErneuern()
    {
        if (_freigabe.Adresse == _qrAdresse) return;
        _qrAdresse = _freigabe.Adresse;
        _qrPng = _qrAdresse is null ? null : QrBild.Png(new Uri(_qrAdresse, ANMELDESEITE));
    }
}
