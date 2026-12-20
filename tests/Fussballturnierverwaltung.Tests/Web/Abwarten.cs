using Bunit;
using Microsoft.AspNetCore.Components;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Wartet auf etwas, das kein Zeichnen meldet, etwa JS-Aufrufe aus <c>OnAfterRender</c> (#823):
/// <c>WaitForAssertion</c> prüft nur beim Zeichnen, und zwar bevor <c>OnAfterRender</c> lief. Ohne weiteres Zeichnen
/// bemerkt es den Aufruf nie.</summary>
internal static class Abwarten
{
    public static async Task AbwartenAsync<T>(this IRenderedComponent<T> gerendert, Action pruefung)
        where T : IComponent
    {
        var ende = Environment.TickCount64 + (long)BunitContext.DefaultWaitTimeout.TotalMilliseconds;
        while (true)
        {
            try
            {
                await gerendert.InvokeAsync(pruefung);
                return;
            }
            catch (Exception) when (Environment.TickCount64 < ende)
            {
                await Task.Delay(10, Xunit.TestContext.Current.CancellationToken);
            }
        }
    }
}
