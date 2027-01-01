# Seed (Infrastructure)

## Seed-Bildmaterial (#633)

Only the flag-icons flags (MIT) are in the repo (`Seed/Bildmaterial/Flaggen/`). Crests, team images, logos and the
Chinese Taipei Olympic flag are protected: never commit them here, they belong in the private repo
`Turnierverwaltung-Bildmaterial`, cloned into the git-ignored `Seed/Bildmaterial/Privat/`. The build embeds both
(public first). CI has no `Privat` folder: tests build the seed via `SeedTestDienst` (`KeineBilder` = without images).

## Aus dem Seed gestrichene Vereine (#592)

Die Nachrüstung legt nur an, was fehlt. Streicht man einen Verein aus `VereinsmannschaftenSeedDaten`, trägt man ihn
zusätzlich in `VereinsDublettenBereinigung.Entfernte` ein (mit den früheren Seed-Werten): der Start löscht ihn in
bestehenden Datenbanken, aber nur unverändert und unverwendet. Die Verweisprüfung (`IstVerwendet`) listet alle
Fremdschlüssel auf `Mannschaften` von Hand – bei einer neuen Tabelle mit Verweis dort ergänzen.
