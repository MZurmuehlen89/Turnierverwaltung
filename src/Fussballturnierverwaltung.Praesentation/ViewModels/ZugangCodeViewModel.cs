using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using QRCoder;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>QR-Code und PIN des gewählten Benutzers (#658). Erscheinen erst auf Wunsch, damit Umstehende sie nicht
/// nebenbei sehen; nie ins Log (K11).</summary>
public partial class ZugangCodeViewModel(BenutzerkontoService service, IServerAdresse server) : ObservableObject
{
    private const int PIXEL_JE_MODUL = 8;
    private const string FRIST_ABGELAUFEN =
        "Die Frist ist abgelaufen, mit diesem Code kann sich niemand anmelden. Verlängere „Gültig bis“ oder erzeuge einen neuen Code.";

    /// <summary>Zählt jedes Verbergen: Kommt ein Code erst danach an, gehört er zu niemandem mehr.</summary>
    private int _stand;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstSichtbar))]
    private string? _pin;

    /// <summary>PNG des QR-Codes; null ohne laufenden Server.</summary>
    [ObservableProperty] private byte[]? _qrPng;

    [ObservableProperty] private string? _hinweis;

    public bool IstSichtbar => Pin is not null;

    public async Task ZeigenAsync(int benutzerId, bool istAbgelaufen = false)
    {
        Verbergen();
        int stand = _stand;
        var gefunden = await service.CodeAbrufenAsync(benutzerId);
        if (stand != _stand) return;
        if (gefunden is not { } code)
        {
            Hinweis = "Der Code ist auf diesem Rechner nicht lesbar. „Neuer Code“ erzeugt einen neuen.";
            return;
        }

        Pin = code.Pin;
        if (server.Adresse is { } adresse)
            QrPng = QrBild(Zugangslink.Fuer(adresse, code));
        else
            Hinweis = "Den QR-Code gibt es, sobald der Web-Zugang eingeschaltet ist.";
        if (istAbgelaufen) Hinweis = FRIST_ABGELAUFEN;
    }

    public void Verbergen()
    {
        _stand++;
        Pin = null;
        QrPng = null;
        Hinweis = null;
    }

    private static byte[] QrBild(Uri link)
    {
        using var generator = new QRCodeGenerator();
        using var daten = generator.CreateQrCode(link.AbsoluteUri, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(daten);
        return png.GetGraphic(PIXEL_JE_MODUL);
    }
}
