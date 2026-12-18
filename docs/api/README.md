# REST-Antworten – Beispiele für das Frontend

Echte Antworten des Hosts im Entwicklungsmodus (Toyota- und Fronius-Fake mit den **anonymisierten** Fixtures aus
`tests/Deneb.Plugins.Auto.Tests/Fixtures/toyota/` und `tests/Deneb.Plugins.Pv.Tests/Fixtures/fronius/`).
Vorlage für die TypeScript-Typen in Angular.

| Datei | Endpunkt | Typ im Backend |
|---|---|---|
| `plugins.json` | `GET /api/plugins` | `PluginInfo` (`src/Deneb.Host/Plugins/PluginEndpoints.cs`) |
| `auto-tile.json` | `GET /api/plugins/auto/tile` | `AutoTileData` (`src/Deneb.Plugins.Auto/Model/AutoViewModels.cs`) |
| `auto-detail.json` | `GET /api/plugins/auto/detail` | `AutoDetailData` (ebenda) |
| `pv-tile.json` | `GET /api/plugins/pv/tile` | `PvTileData` (`src/Deneb.Plugins.Pv/Model/PvViewModels.cs`) |
| `pv-detail.json` | `GET /api/plugins/pv/detail` | `PvDetailData` (ebenda) |

Verbindlich sind die C#-Typen; dort steht auch, was jedes Feld bedeutet.

- JSON in camelCase, Enums als String (`"NotCharging"`, `"Charging"`, `"Warning"` …), Zeiten UTC mit Offset.
- Ein Abschnitt ist `null`, solange sein Toyota-Endpunkt noch nie erfolgreich war (z. B. `vehicle`, wenn
  `/v1/vehicle/status` bisher nie geantwortet hat). Welche Teile veraltet sind, steht in `sources` (nur Detail).
- Deutsche Titel kommen für Meldungen, Warnungen und Service-Kategorien vom Backend; feste Zustände
  (verriegelt, lädt, Türnamen wie `"rearBack"`) beschriftet das Frontend.
- Benachrichtigungen sind nach Zeit sortiert (neueste zuerst); die Gruppierung nach Tag in Europe/Berlin macht das Frontend.
- Die Kachel enthält nur Ladestand, Reichweite und `mileage`; alles Weitere steht im Detail.
- `mileage` (Kachel und Detail, identisch) ist `null`, wenn `Auto:Mileage:StartDate` fehlt. `year`/`month` sind `null` vor dem Starttag
  oder ohne Kilometerstand. Tage ohne Uhrzeit (`"2026-12-01"`), `end` einschließlich; `percent` ist abgerundet und
  kann über 100 liegen; `warning` entscheidet das Backend (ab `warnAtPercent`).

PV (`pv-*.json`):

- Leistungen in W (ganzzahlig), Energien in Wh, Ladestand in % (eine Nachkommastelle).
- Vorzeichen wie bei Fronius: `gridW` + = Netzbezug, − = Einspeisung; `batteryW` + = Entladen, − = Laden.
- `now` fasst alle Anlagen zusammen. `complete: false` heißt: mindestens eine Anlage fehlt, die Summen sind zu niedrig.
  `loadW` ist `null`, wenn keine erreichbare Anlage einen Zähler hat.
- `today.points` sind 5-Minuten-Mittel aus der eigenen Aufzeichnung (ab `recordedFrom`); die Tagesenergien in
  `today` stammen daraus. `energy.todayWh` dagegen sind die Tageszähler der Wechselrichter.
- Im Beispiel lief der Host erst wenige Sekunden, deshalb hat `today` nur einen Punkt.

Live-Updates per SignalR (`/hubs/dashboard`): `PluginUpdated(id)` nach erfolgreichem Abruf (Status, Kachel und
ggf. Detail neu laden), `PluginRefreshFailed(id)` nach einem Fehler (nur Status neu laden, `lastError` anzeigen).

Die Frontend-Tests (`web/projects/plugin-auto/…/*.spec.ts`, `web/projects/plugin-pv/…/*.spec.ts`) rendern diese Dateien.
Ändert sich das Backend-Modell, die Dateien neu erzeugen und die Tests laufen lassen.

Neu erzeugen: Host mit `dotnet run --project src/Deneb.Host` starten, dann die Endpunkte abrufen und
formatiert speichern. Vorher `Toyota__Mode=Fake` und `Fronius__Mode=Fake` setzen – im Entwicklungsmodus fragt der
Host sonst das echte Fahrzeug und die echten Anlagen ab. Vor dem Commit prüfen, dass nur Platzhalter enthalten sind.
