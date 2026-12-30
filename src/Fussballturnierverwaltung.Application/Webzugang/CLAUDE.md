# CLAUDE.md — Webzugang

Netzfreigabe (#843): der Web-Zugang im eigenen Netz, nur HTTPS mit eigener Domain. Server-Prüfungen:
`src/Fussballturnierverwaltung.Web/CLAUDE.md`; App startet den Server: Infrastructure-`CLAUDE.md` (#52).

## Zustand (`Netzfreigabe`)

- **Gesperrt bis Teil B** (Zertifikat besorgen, Handytest): `new Freigabesperre(Aktiv: true)` in
  `AddNetzfreigabe`. `NetzfreigabeTests.InDerApp_IstDieFreigabeGesperrt` hält das fest; erst Teil B nimmt beides weg.
- **Gilt ohne die Seite** und bis zum Programmende, nie gespeichert. Solange freigegeben ist, prüft sie selbst alle 3 s;
  ohne Netz oder mit stummem Router bleiben 10 s, anderes oder öffentliches Netz beendet sofort.
- **Selbes Netz** = selber Router (MAC), auch nach Kabel ↔ WLAN oder neuer Adresse; nennt er sich nicht, zählen Adresse
  und Netzname.
- **Einschalten dauert** (Zertifikat, Firewall, Netz, Neustart): `IstEingeschaltet` steht schon dann auf an, Ausschalten
  in der Zeit nimmt es zurück.
- Die Ansichten prüfen im Sekundentakt: `NetzfreigabeViewModel` meldet nur sichtbare Änderungen (sonst flackert der QR).

## Windows (`Infrastructure/Webzugang`)

- **Verbindung:** physischer Adapter nur über das Flag „HardwareInterface“ aus `GetIfEntry2` (VPN und virtuelle nie);
  Standardrouten aus `GetIpForwardTable` (dessen Metrik enthält die der Schnittstelle schon).
- **Netzart und -name:** Network List Manager nur über typisierte `[ComImport]`-Schnittstellen; mit `dynamic`
  scheitert `GetAdapterId`.
- **Firewall:** Lesen über `HNetCfg.FwPolicy2` geht ohne Administratorrechte. Anlegen läuft erhöht über `cmd`/`netsh`:
  Ein Pfad mit `%` oder `"` wird abgelehnt, nie maskiert. Die Regel nennt das Programm, das wirklich läuft
  (`WebProgramm`, auch bei `Web:Programm`).

## Tests

`Tests/Webzugang/`: `NetzAttrappen` (Netz, Firewall, Zertifikat, Uhr mit Zeitgebern), Testzertifikat aus
`TestZertifikat`. Von den Windows-Aufrufen prüft ein Test nur das Lesen (`NetzauswahlTests`), das Anlegen der Regel
nicht.
