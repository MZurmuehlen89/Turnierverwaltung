# Hinweise zu Inhalten Dritter

## flag-icons

Die Länderflaggen unter `src/Fussballturnierverwaltung.Infrastructure/Seed/Bildmaterial/Flaggen/` sind aus den
SVG-Dateien von [flag-icons](https://github.com/lipis/flag-icons) gerastert (Zuordnung FIFA-Code → Flagge:
`tools/seed-bildmaterial/flaggen_mapping.tsv`).

```
The MIT License (MIT)

Copyright (c) 2013 Panayiotis Lipiridis

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Fluent UI System Icons

Die SVG-Pfade der Befehlssymbole der Web-Oberfläche in `src/Fussballturnierverwaltung.Web/Symbole/SymbolSvg.cs` und die
in beiden Oberflächen gezeichneten Pfade in `src/Fussballturnierverwaltung.Praesentation/Ribbon/SymbolPfade.cs` stammen
aus den [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) (Variante Regular, 20 px),
entnommen dem NuGet-Paket `Microsoft.FluentUI.AspNetCore.Components.Icons` 5.1.0.

```
MIT License

Copyright (c) 2020 Microsoft Corporation

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Nicht enthalten: Wappen und Logos

Vereinswappen, Bilder der Nationalmannschaften, Turnier- und Verbandslogos sowie die olympische Flagge von Chinesisch
Taipei sind Marken oder urheberrechtlich geschützt und deshalb **nicht** Teil dieses Repos. Die Anwendung zeigt an
ihrer Stelle einen Platzhalter. Die Skripte unter `tools/seed-bildmaterial` dokumentieren, wie das Bildmaterial
beschafft wurde.

## Daten

Ranglisten, Abschlusstabellen und Turniermodi im Seed sind Fakten aus öffentlichen Quellen. Jede Rangliste nennt ihre
Quelle und den Abrufstand (`QuelleText`); übernommen sind nur die Werte, kein Text der Quellen.

## Im Installer mitgeliefert (#52)

Der Installer (`build/Installer-Bauen.ps1`) legt diese Programme Dritter zur Turnierverwaltung dazu.

### PostgreSQL

Programme von [EDB](https://www.enterprisedb.com/download-postgresql-binaries) im Ordner `pgsql\`; die Lizenzen der darin
enthaltenen Bibliotheken liegen dort bei.

```
PostgreSQL Database Management System
(formerly known as Postgres, then as Postgres95)

Portions Copyright (c) 1996-2026, PostgreSQL Global Development Group
Portions Copyright (c) 1994, The Regents of the University of California

Permission to use, copy, modify, and distribute this software and its
documentation for any purpose, without fee, and without a written agreement is
hereby granted, provided that the above copyright notice and this paragraph and
the following two paragraphs appear in all copies.

IN NO EVENT SHALL THE UNIVERSITY OF CALIFORNIA BE LIABLE TO ANY PARTY FOR
DIRECT, INDIRECT, SPECIAL, INCIDENTAL, OR CONSEQUENTIAL DAMAGES, INCLUDING LOST
PROFITS, ARISING OUT OF THE USE OF THIS SOFTWARE AND ITS DOCUMENTATION, EVEN IF
THE UNIVERSITY OF CALIFORNIA HAS BEEN ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

THE UNIVERSITY OF CALIFORNIA SPECIFICALLY DISCLAIMS ANY WARRANTIES, INCLUDING,
BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A
PARTICULAR PURPOSE. THE SOFTWARE PROVIDED HEREUNDER IS ON AN "AS IS" BASIS, AND
THE UNIVERSITY OF CALIFORNIA HAS NO OBLIGATIONS TO PROVIDE MAINTENANCE,
SUPPORT, UPDATES, ENHANCEMENTS, OR MODIFICATIONS.
```

### .NET, Windows App SDK und Visual-C++-Laufzeit

Die Programme sind eigenständig gebaut und bringen ihre Laufzeiten mit: [.NET](https://github.com/dotnet/runtime) und
ASP.NET Core (MIT-Lizenz, © .NET Foundation and Contributors), das [Windows App SDK](https://github.com/microsoft/WindowsAppSDK)
und die Visual-C++-Laufzeit (beide nach den Microsoft-Software-Lizenzbedingungen, die ihre Weitergabe mit einer
Anwendung erlauben).
