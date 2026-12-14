// Spike #789, Frage d): TV-Ziehung der Ligaphase im Browser. Setzt die Spike-Ligaphase zurück, startet den TV-Modus,
// beobachtet 12 s lang die Schritte (Abstand zwischen Fortschrittsänderungen) und überspringt dann den Rest.
const q = s => document.querySelector(`[data-testid="${s}"]`);
const qa = s => document.querySelectorAll(`[data-testid="${s}"]`);
const warte = ms => new Promise(r => setTimeout(r, ms));
const bereit = () => q('Hauptfenster.Ladezustand')?.dataset.status === 'Bereit';
const bis = async (f, limit = 20000) => { const t0 = performance.now(); while (!f()) { if (performance.now() - t0 > limit) return false; await warte(5); } return true; };
const waehle = (kennung, text) => { const s = q(kennung); s.value = [...s.options].find(o => o.text.startsWith(text)).value; s.dispatchEvent(new Event('change', { bubbles: true })); };
const e = {};
q('Navigation.Turnierdurchfuehrung').click(); await bis(() => bereit() && q('Turnierdurchfuehrung.Turnier'));
q('Turnierdurchfuehrung.Reiter0').click(); await bis(() => bereit() && q('Auslosung.Ergebnis'));
await bis(() => [...q('Turnierdurchfuehrung.Turnier').options].some(o => o.text.startsWith('Spike Ligaphase'))); waehle('Turnierdurchfuehrung.Turnier', 'Spike Ligaphase'); await bis(() => bereit() && qa('Auslosung.Eintrag').length > 0);
qa('Auslosung.Eintrag')[0].click(); await bis(() => bereit() && (qa('Matrix.Topf').length > 0 || q('Ziehung.TvStarten')));
if (!q('Ziehung.TvStarten')) {
  q('Befehlsleiste.AuslosungZuruecksetzen').click();
  await bis(() => q('Dialog') || q('Ziehung.TvStarten'), 5000);
  if (q('Dialog')) { e.rueckfrage = q('Dialog').innerText.replace(/\s+/g, ' ').slice(0, 120); q('Dialog.Knopf0').click(); }
  e.zurueckgesetzt = await bis(() => bereit() && q('Ziehung.TvStarten'));
}
q('Ziehung.TvStarten').click();
e.tvSichtbar = await bis(() => q('Ziehung.Tv'));
const abstaende = []; let letzter = q('Ziehung.Fortschritt')?.innerText, t = performance.now();
const ende = performance.now() + 12000;
while (performance.now() < ende) {
  const jetzt = q('Ziehung.Fortschritt')?.innerText;
  if (jetzt !== letzter) { abstaende.push(Math.round(performance.now() - t)); t = performance.now(); letzter = jetzt; }
  await warte(5);
}
e.fortschritt = letzter; e.schritteIn12s = abstaende.length; e.abstaendeMs = abstaende.slice(0, 12);
e.mannschaft = q('Ziehung.Mannschaft')?.innerText;
return JSON.stringify(e);
