namespace Fussballturnierverwaltung.Application.Webzugang;

/// <summary>Name und Zertifikat, wie sie auf diesem PC liegen.</summary>
/// <param name="Name">Rechnername im Netz oder <c>null</c>, solange keiner eingerichtet ist.</param>
/// <param name="GueltigBis">Ablauf des Zertifikats in Ortszeit oder <c>null</c> ohne lesbares Zertifikat.</param>
public sealed record Zertifikatsstand(string? Name, string Ordner, DateTime? GueltigBis);

public interface IZertifikatAblage
{
    Zertifikatsstand Lesen();
}

/// <summary>Was der Freigabe noch fehlt.</summary>
public enum Hindernis
{
    NameUndZertifikatFehlen,
    ZertifikatAbgelaufen,
    KeinNetz,
    NetzNichtPrivat,
    FirewallSperrt,
}

/// <summary>Was die Freigabe außer dem Netz braucht (#843): Name mit Zertifikat und die Firewall-Regel.</summary>
public sealed class Freigabevoraussetzungen(IFirewall firewall, IZertifikatAblage ablage, TimeProvider zeit)
{
    private bool _firewallOffen;

    /// <summary>Gültig nach <see cref="LesenAsync"/>.</summary>
    public Zertifikatsstand Zertifikat { get; private set; } = new(null, "", null);

    public async Task LesenAsync()
    {
        Zertifikat = ablage.Lesen();
        _firewallOffen = await firewall.LaesstDurchAsync(Netzzugang.STANDARDPORT);
    }

    public Task FirewallFreigebenAsync() => firewall.FreigebenAsync(Netzzugang.STANDARDPORT);

    /// <returns>Was mit dieser Netzverbindung noch fehlt.</returns>
    public IReadOnlyList<Hindernis> Hindernisse(Netzverbindung? verbindung) => Ermitteln(verbindung).ToList();

    private IEnumerable<Hindernis> Ermitteln(Netzverbindung? verbindung)
    {
        if (Zertifikat is not { Name: not null, GueltigBis: { } gueltigBis }) yield return Hindernis.NameUndZertifikatFehlen;
        else if (gueltigBis < zeit.GetLocalNow().DateTime) yield return Hindernis.ZertifikatAbgelaufen;
        if (verbindung is null) yield return Hindernis.KeinNetz;
        else if (verbindung.Kategorie != Netzkategorie.Privat) yield return Hindernis.NetzNichtPrivat;
        if (!_firewallOffen) yield return Hindernis.FirewallSperrt;
    }
}
