// Spike #789, Frage c): Liga mit 380 Spielen. Wird per javascript_tool im Browser ausgeführt.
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
e.turnierWaehlen = await messen(() => waehle('Turnierdurchfuehrung.Turnier', 'Spike Liga'), () => bereit() && q('Spielplan.Runde').options.length > 1);
e.rundeWaehlen = await messen(() => waehle('Spielplan.Runde', 'Saison'), () => bereit() && qa('Spielplan.Spiel').length > 0);
e.alleSpieltage = await messen(() => waehle('Spielplan.Spieltag', 'Alle'), () => bereit() && qa('Spielplan.Spiel').length >= 380);
const auswahl = [];
for (const i of [17, 101, 200, 288, 377]) {
  const z = qa('Spielplan.Spiel')[i]; const heim = z.children[2].innerText;
  auswahl.push(await messen(() => z.click(), () => z.classList.contains('gewaehlt') && q('Spielplan.Formular').querySelector('h2')?.innerText.startsWith(heim)));
  await warte(100);
}
e.auswahlMs = auswahl; e.auswahlMedian = median(auswahl);
const feld = q('Spielplan.ToreHeim');
e.tippenBisSpeichern = await messen(() => { feld.value = String(Number(feld.value) + 1); feld.dispatchEvent(new Event('input', { bubbles: true })); }, () => !q('Befehlsleiste.Speichern').disabled);
e.zeilen = qa('Spielplan.Spiel').length;
e.domKnoten = document.getElementsByTagName('*').length;
return JSON.stringify(e);
