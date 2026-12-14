// Spike #789, Frage c): DFB-Pokal mit 64 Teams, Gesamtübersicht des Turnierbaums (63 Karten).
const q = s => document.querySelector(`[data-testid="${s}"]`);
const qa = s => document.querySelectorAll(`[data-testid="${s}"]`);
const warte = ms => new Promise(r => setTimeout(r, ms));
const bereit = () => q('Hauptfenster.Ladezustand')?.dataset.status === 'Bereit';
const messen = async (aktion, fertig, limit = 20000) => {
  const t0 = performance.now(); aktion();
  while (!fertig()) { if (performance.now() - t0 > limit) return -1; await warte(2); }
  await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
  return Math.round(performance.now() - t0);
};
const waehle = (kennung, text) => { const s = q(kennung); s.value = [...s.options].find(o => o.text.startsWith(text)).value; s.dispatchEvent(new Event('change', { bubbles: true })); };
const median = a => [...a].sort((x, y) => x - y)[Math.floor(a.length / 2)];
const e = {};
e.seiteOeffnen = await messen(() => q('Navigation.Turnierdurchfuehrung').click(), () => bereit() && q('Turnierdurchfuehrung.Turnier'));
e.reiterSpielplan = await messen(() => q('Turnierdurchfuehrung.Reiter1').click(), () => bereit() && q('Spielplan.Runde'));
e.turnierWaehlen = await messen(() => waehle('Turnierdurchfuehrung.Turnier', 'Spike Pokal'), () => bereit() && q('TurnierBaum.Gesamtuebersicht'));
const zyklen = [];
for (let i = 0; i < 3; i++) {
  zyklen.push(await messen(() => q('TurnierBaum.Gesamtuebersicht').click(), () => qa('TurnierBaum.Karte').length >= 63));
  e.karten = qa('TurnierBaum.Karte').length;
  e.domKnoten = document.getElementsByTagName('*').length;
  if (i < 2) await messen(() => q('TurnierBaum.Rundenweise').click(), () => q('TurnierBaum.Gesamtuebersicht'));
}
e.gesamtansichtMs = zyklen; e.gesamtansichtMedian = median(zyklen);
// Klick auf eine Karte der 1. Runde (die 2. Runde hat noch keine Spiele): zurück zur rundenweisen Ansicht mit dieser Runde im Spielplan
e.karteKlick = await messen(() => qa('TurnierBaum.Karte')[5].click(), () => bereit() && q('Spielplan.Runde') && qa('Spielplan.Spiel').length > 0);
return JSON.stringify(e);
