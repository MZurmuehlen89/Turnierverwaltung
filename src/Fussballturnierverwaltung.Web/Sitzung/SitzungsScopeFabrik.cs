namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary><see cref="IServiceScopeFactory"/> für den <c>NavigationService</c> einer Sitzung (#794): Jeder neue
/// Seiten-Scope kennt danach seine Sitzung (<see cref="SitzungsKontext"/>). Freigegeben werden die Seiten-Scopes vom
/// <c>NavigationService</c> selbst, beim Seitenwechsel und am Ende der Sitzung.</summary>
public sealed class SitzungsScopeFabrik(IServiceProvider sitzung) : IServiceScopeFactory
{
    private readonly IServiceScopeFactory _root = sitzung.GetRequiredService<IServiceScopeFactory>();

    public IServiceScope CreateScope()
    {
        var scope = _root.CreateScope();
        scope.ServiceProvider.GetRequiredService<SitzungsKontext>().AlsSeiteVon(sitzung);
        return scope;
    }
}
