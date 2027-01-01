# Realismustests der Simulation

**Realism tests** (#678, `Simulation/SimulationsRealismusTests`, helpers in `Simulation/Realismus/`): distribution tests
of the detailed simulation against real target values (result distribution, Dixon-Coles, goal minutes, protecting a
lead, draw rate per favourite class, red cards). One shared Monte-Carlo sample per class fixture (100 Bundesliga
seasons, seed 678, ~3 s); targets and their sources are in the class comment and in `tools/Realismus-Zielwerte/`. They
are not meant to kill mutants. **Noise margin (#683):** every band lives once in the catalog `Realismus/Realismuskennzahlen`
(name, band, target text, measurement); a test estimates the Monte-Carlo noise of each metric from its own sample
(`Rauschschaetzung`, jackknife leaving out one of the 100 seasons at a time) and turns red only when the metric exceeds the band by more than 2 standard
errors (`Bandpruefung`). Exception: the draw rate per favourite class is a maximum over classes, which the jackknife
cannot estimate (it overstated the noise by 1.7×); it is checked against its band without margin (`MitRauschzuschlag: false`).
**Block choice per metric (#685):** a metric that measures only half B (`Realismuskennzahl.NurHaelfteB`) leaves out only
the 50 blocks of half B (k = 50), because a block of half A leaves θᵢ unchanged; all others use all 100 blocks.
The jackknife runs only for a metric outside its band; the report line shows
value ± SE where one was estimated.
**Measurement series** (`Realismus/RealismusMessreihe`, `Explicit`): call and interpretation are in the skill `realismus-messreihe` (`.claude/skills/`). **Design rules that stay here:** a metric the simulation misses is **not** loosened — its test carries an unconditional `Skip` naming the measured value and the fixing issue; a class built from a noisy per-pairing estimate (half A) must not use it as the prediction as well (group by A, measure in B; draw-rate classes use cross estimation, #679); never move bands or the seed by hand after a simulation change — run the series.
