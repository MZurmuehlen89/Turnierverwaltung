// Spike #789, Frage d): TV-Ziehung überspringen, bis das Ergebnis (4 Matrizen) steht.
const q = s => document.querySelector(`[data-testid="${s}"]`);
const qa = s => document.querySelectorAll(`[data-testid="${s}"]`);
const warte = ms => new Promise(r => setTimeout(r, ms));
const t0 = performance.now();
q('Ziehung.Ueberspringen')?.click();
while (!(qa('Matrix.Topf').length >= 4 && !q('Ziehung.Tv'))) { if (performance.now() - t0 > 30000) return '{"ende":-1}'; await warte(5); }
return JSON.stringify({ ueberspringenBisErgebnisMs: Math.round(performance.now() - t0), toepfe: qa('Matrix.Topf').length });
