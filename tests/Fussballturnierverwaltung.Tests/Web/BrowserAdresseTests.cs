using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Components;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#843 K9: welche Adresse die QR-Codes im Web nennen.</summary>
public class BrowserAdresseTests
{
    [Fact]
    public void OhneFreigabe_GiltDieAdresseDesBrowsers() =>
        new BrowserAdresse(new AmPc()).Adresse.Should().Be(new Uri("http://localhost:5080/"));

    [Fact]
    public void MitFreigabe_GiltDerNameImNetz_AuchAmPc()
    {
        var netz = new Netzzugang("turnier.example.org", IPAddress.Parse("192.168.1.20"), 5443, "x");

        new BrowserAdresse(new AmPc(), netz).Adresse.Should().Be(new Uri("https://turnier.example.org:5443/"));
    }

    private sealed class AmPc : NavigationManager
    {
        public AmPc() => Initialize("http://localhost:5080/", "http://localhost:5080/");
    }
}
