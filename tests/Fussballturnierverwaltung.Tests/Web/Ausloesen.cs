using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Sucht ein Element und löst das Ereignis im selben Schritt des Renderers aus (#823). Zwischen einer Suche
/// im Testthread und dem Ereignis kann die Komponente nach asynchroner Arbeit neu zeichnen; das gefundene Element trägt
/// dann veraltete Handler (<c>UnknownEventHandlerIdException</c>, nur unter Last). Die Suche wartet, bis sie gelingt.</summary>
internal static class Ausloesen
{
    public static Task AusloesenAsync<T>(this IRenderedComponent<T> gerendert, string selektor, Action<IElement> ereignis)
        where T : IComponent =>
        gerendert.AusloesenAsync(() => gerendert.Find(selektor), ereignis);

    /// <summary>Für Elemente, die ein Selektor allein nicht trifft (n-ter Treffer, Zeile mit bestimmtem Text).</summary>
    public static Task AusloesenAsync<T>(this IRenderedComponent<T> gerendert, Func<IElement> suche, Action<IElement> ereignis)
        where T : IComponent
    {
        gerendert.WaitForAssertion(() => suche());
        return gerendert.InvokeAsync(() => ereignis(suche()));
    }
}
