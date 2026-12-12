using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Rahmen der TV-Ziehung ohne Oberfläche (#785).</summary>
public class ZiehungViewModelTests
{
    [Fact]
    public async Task RestSofortAnzeigen_BeendetDieZiehungOhneWeitereSchritte()
    {
        var ziehung = new ZiehungViewModel();
        int schritte = 0;
        ziehung.AnimationUeberspringenCommand.CanExecute(null).Should().BeFalse("ohne Ziehung gibt es nichts zu überspringen");

        var lauf = ziehung.AbspielenAsync(2, manuell: true, async () =>
        {
            ziehung.BannerMannschaftZeigen("FC Beispiel", "Topf 1");
            await ziehung.WarteAufSchrittAsync(TimeSpan.Zero);
            schritte++;
        });
        ziehung.AnimationWartetAufWeiter.Should().BeTrue();
        ziehung.AnimationUeberspringenCommand.CanExecute(null).Should().BeTrue();

        ziehung.AnimationUeberspringenCommand.Execute(null);
        await lauf.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        schritte.Should().Be(0, "der Ablauf bricht am laufenden Warten ab");
        ziehung.AnimationLaeuft.Should().BeFalse("danach erscheint das Ergebnis");
        ziehung.AnimationWartetAufWeiter.Should().BeFalse();
        ziehung.AnimationBannerMannschaft.Should().BeNull();
        ziehung.AnimationUeberspringenCommand.CanExecute(null).Should().BeFalse();
    }
}
