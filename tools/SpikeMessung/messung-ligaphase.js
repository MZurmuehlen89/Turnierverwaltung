// Spike #789, Frage c): Ligaphase mit 36 Teams, Ergebnis als Gegnermatrix (4 Töpfe, 36 Zeilen, 288 Zellen).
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
e.reiterAuslosung = await messen(() => q('Turnierdurchfuehrung.Reiter0').click(), () => bereit() && q('Auslosung.Ergebnis'));
e.turnierWaehlen = await messen(() => waehle('Turnierdurchfuehrung.Turnier', 'Spike Ligaphase'), () => bereit() && qa('Auslosung.Eintrag').length > 0);
let ersterTopf = -1; const t0 = performance.now();
e.auslosungAlleToepfe = await messen(() => qa('Auslosung.Eintrag')[0].click(), () => {
  if (ersterTopf < 0 && qa('Matrix.Topf').length > 0) ersterTopf = Math.round(performance.now() - t0);
  return bereit() && qa('Matrix.Topf').length >= 4; });
e.auslosungErsterTopf = ersterTopf;
if (qa('Matrix.Team').length === 0) { e.fehlt = q('Auslosung.Ergebnis')?.innerText + ' | ' + [...qa('Auslosung.Eintrag')].map(x => x.innerText).join(';') + ' | ' + q('Hauptfenster.Ladezustand')?.dataset.status; return JSON.stringify(e); }
const fokus = [];
for (const i of [3, 11, 20, 29, 35]) {
  const t = qa('Matrix.Team')[i]; const name = t.innerText.trim();
  fokus.push(await messen(() => t.click(), () => (q('Matrix.FokusTitel')?.innerText ?? '').endsWith(name)));
  await warte(100);
}
e.fokusMs = fokus; e.fokusMedian = median(fokus);
e.zellen = qa('Matrix.Zelle').length;
e.domKnoten = document.getElementsByTagName('*').length;
return JSON.stringify(e);
