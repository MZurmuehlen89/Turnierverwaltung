using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage a): <see cref="IServiceScopeFactory"/> für den unveränderten <c>NavigationService</c>
/// aus Praesentation. Jeder neue Seiten-Scope bekommt den Verweis auf die Sitzung (<see cref="SitzungsKontext"/>).
/// Liegt selbst im Circuit-Scope: endet die Sitzung, gibt sie den noch offenen Seiten-Scope frei (der
/// <c>NavigationService</c> ist nicht <c>IDisposable</c> und hielte ihn sonst bis zur Garbage Collection).</summary>
public sealed class SitzungsScopeFabrik(IServiceProvider sitzung, SitzungsKontext kontext, ILogger<SitzungsScopeFabrik> logger)
    : IServiceScopeFactory, IDisposable
{
    private readonly IServiceScopeFactory _root = sitzung.GetRequiredService<IServiceScopeFactory>();
    private readonly List<IServiceScope> _offene = [];

    public IServiceScope CreateScope()
    {
        var scope = new BeobachteterScope(_root.CreateScope(), this);
        scope.ServiceProvider.GetRequiredService<SitzungsKontext>().AlsSeiteVon(sitzung, kontext.Id);
        lock (_offene) _offene.Add(scope);
        SpikeZaehler.SeitenScopeAngelegt();
        return scope;
    }

    private void Freigegeben(IServiceScope scope)
    {
        lock (_offene) _offene.Remove(scope);
        SpikeZaehler.SeitenScopeFreigegeben();
    }

    public void Dispose()
    {
        IServiceScope[] rest;
        lock (_offene) rest = [.. _offene];
        logger.LogInformation("Sitzung {Sitzung} endet, gibt {Anzahl} Seiten-Scope(s) frei", kontext.Id, rest.Length);
        foreach (var scope in rest) scope.Dispose();
    }

    private sealed class BeobachteterScope(IServiceScope innen, SitzungsScopeFabrik fabrik) : IServiceScope
    {
        private bool _frei;
        public IServiceProvider ServiceProvider => innen.ServiceProvider;

        public void Dispose()
        {
            if (_frei) return;
            _frei = true;
            innen.Dispose();
            fabrik.Freigegeben(this);
        }
    }
}
