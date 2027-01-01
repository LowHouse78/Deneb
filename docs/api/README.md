# REST-Antworten – Beispiele für das Frontend

Echte Antworten des Hosts im Entwicklungsmodus (Toyota- und Fronius-Fake mit den **anonymisierten** Fixtures aus
`tests/Deneb.Plugins.Auto.Tests/Fixtures/toyota/` und `tests/Deneb.Plugins.Pv.Tests/Fixtures/fronius/`, Kalender und Astro
mit der Demo-Quelle).
Vorlage für die TypeScript-Typen in Angular.

| Datei | Endpunkt | Typ im Backend |
|---|---|---|
| `plugins.json` | `GET /api/plugins` | `PluginInfo` (`src/Deneb.Host/Plugins/PluginEndpoints.cs`) |
| `auto-tile.json` | `GET /api/plugins/auto/tile` | `AutoTileData` (`src/Deneb.Plugins.Auto/Model/AutoViewModels.cs`) |
| `auto-detail.json` | `GET /api/plugins/auto/detail` | `AutoDetailData` (ebenda) |
| `pv-tile.json` | `GET /api/plugins/pv/tile` | `PvTileData` (`src/Deneb.Plugins.Pv/Model/PvViewModels.cs`) |
| `pv-detail.json` | `GET /api/plugins/pv/detail` | `PvDetailData` (ebenda) |
| `pv-day.json` | `GET /api/plugins/pv/detail/2026-12-16` | `PvPastDay` (ebenda) |
| `calendar-tile.json` | `GET /api/plugins/calendar/tile` | `CalendarTileData` (`src/Deneb.Plugins.Calendar/Model/CalendarViewModels.cs`) |
| `calendar-detail.json` | `GET /api/plugins/calendar/detail` | `CalendarMonthData` (ebenda) |
| `astro-tile.json` | `GET /api/plugins/astro/tile` | `AstroTileData` (`src/Deneb.Plugins.Astro/Model/AstroViewModels.cs`) |
| `astro-detail.json` | `GET /api/plugins/astro/detail` | `AstroDetailData` (ebenda) |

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
  `loadW` ist `null`, wenn keine erreichbare Anlage einen Zähler hat. `loadW` ist der Gesamtverbrauch, `homeW` der
  Hausverbrauch ohne Auto, `vehicleW` die Ladeleistung der Wallbox (`null` ohne Wallbox oder ohne aktuelle Werte).
- `vehicle` (Kachel: Zustand, Leistung, seit Anstecken; Detail: dazu Phasen, Strom, heute geladen, Modus, Gerät, Grund
  einer Trennung) ist `null`, solange keine Wallbox eingerichtet ist. `state`: `NoCar`, `Charging`, `Waiting`
  (angesteckt, lädt nicht), `Complete`, `Error`, `Offline` (keine Verbindung), `Unknown`. Im Beispiel steckt das Auto,
  lädt aber nicht (erfundene Wallbox-Daten aus `tests/Deneb.Plugins.Pv.Tests/Fixtures/wattpilot`).
- `today.points` sind 5-Minuten-Mittel aus der eigenen Aufzeichnung (ab `recordedFrom`, mit `homeW`/`vehicleW`); die
  Tagesenergien in `today` stammen daraus (`vehicleWh` = davon Auto, `null` ohne Wallbox-Werte). `energy.todayWh` dagegen sind die Tageszähler der Wechselrichter.
- `today.source`: `Recorded` (eigene Aufzeichnung), `Archive` (Archiv der Datamanager), `Mixed` (Lücken aus dem Archiv).
  `dayEnd` ist die nächste Mitternacht (bei der Zeitumstellung nach 23 oder 25 Stunden).
- `pv-day.json` ist ein vergangener Tag aus erfundenen Archivdaten, `history.points` gekürzt (sonst 287–288 Punkte, die
  Tagessummen gelten für den ganzen Tag). Aus dem Archiv sind `vehicleW` und `batteryW` immer `null`. `systemsWithoutData` =
  Anlagen, die für den Tag nichts gespeichert haben, `failedSystems` = gerade nicht abrufbar (später erneut fragen).
  Der erste Aufruf eines Tages dauert mit echten Geräten 10–20 s. 404 für heute, die Zukunft und ungültige Daten.
- Im Beispiel lief der Host erst wenige Sekunden, deshalb hat `today` nur einen Punkt.

Kalender (`calendar-*.json`, erfundene Termine):

- `events`: nach erstem Tag sortiert, darin ganztägige zuerst; Serientermine einzeln. `start`/`end` in UTC, bei ganztägigen
  `null`. `firstDay`/`lastDay` sind Kalendertage in Berlin (`lastDay` einschließlich).
- Die Kachel enthält auch schon beendete Termine von heute; der nächste ergibt sich im Frontend aus der Uhrzeit.
- `GET /api/plugins/calendar/detail` liefert den aktuellen Monat, `…/detail/2027-01` einen anderen (gleicher Typ, 404 bei
  ungültigen oder mehr als 10 Jahre entfernten Monaten). `events` ist vollständig von `from` bis `to`.
- `calendars[].error`: warum der letzte Abruf dieses Kalenders scheiterte, sonst `null`; seine Termine sind dann von früher.
- `source`: `ICal`, `Demo` oder `None` (keine Quelle eingerichtet, dann ist alles leer).
- Erzeugt zu einem festen Zeitpunkt (25.12.2026, 13:15 Berlin: `DemoCalendarSource` mit fester `TimeProvider`).

Astro (`astro-*.json`, Demo-Nacht mit M 33):

- `frames` = ein Eintrag je gespeichertem Bild, älteste zuerst, mit Rohwerten (RMS in ″, Himmelsqualität in mag/″²,
  Belichtung in s, Temperatur in °C, Rotator in Grad). Fehlende Werte sind `null`. Kennzahlen, Zeiträume, Ausreißer und
  Diagramme rechnet das Frontend.
- `source`: `StarMessenger` (empfangen, siehe [`starmessenger-ingest.md`](starmessenger-ingest.md)), `Demo` oder `None` (ausgeschaltet). `session` ist `null`, solange es kein Bild gibt.
  `compare`/`compareFrames`: direkt vorige Session, auch mit anderem Ziel.
- `sessions` (nur Detail): alle Sessions, älteste zuerst. Getrennt wird bei mehr als 4 h Lücke oder neuem Ziel, nicht nach
  Datum. `GET /api/plugins/astro/detail` liefert die neueste, `…/detail/{session.id}` eine bestimmte (gleicher Typ, 404 wenn unbekannt).
- `thresholds`: Grenzen aus den StarMessenger-Bedingungen (`null` = keine Bedingung für diesen Wert).
- `messages[].conditions`: erfüllte Bedingungen; `value` und `actual` sind Strings in invarianter Kultur (`"1.0"`);
  `actual` stammt aus dem Bild `frameId` und ist `null`, wenn es fehlt.
  `triggerKind`: `exposures` | `condition` | `instruction`; `channels`: `pushover`, `ntfy`, `email`.
- `previewDataUrl`: Vorschau des letzten Bildes als `data:`-URL (Demo: SVG), nur im Detail.
- Die Beispiele sind zu einem festen Zeitpunkt erzeugt (17.12.2026, 23:30 Berlin: `DemoAstroSource` mit fester
  `TimeProvider`), weil die Demo-Nacht mit der Uhrzeit wächst. Der laufende Host liefert andere Zeiten und Werte.

Zugangsdaten (`GET/PUT /api/plugins/{id}/credentials`, Typen in `src/Deneb.Host/Plugins/CredentialEndpoints.cs`):

- `GET` liefert `{ fields: [{ key, label, kind, hint, required, source, display }] }`. `kind`: `Secret` | `Identifier` |
  `Address` | `Generated`; `source`: `Stored` | `Configuration` | `Missing`. `display` ist bei `Secret` immer `null`, bei `Identifier`
  gekürzt (`"ma•••@example.com"`), bei `Address` die wirksame Adresse. Kein Beispiel-JSON, damit keine Kontodaten im Repo landen.
- `PUT` mit `{ "values": { "Toyota:Password": "…" } }` (nur `application/json`): fehlender Schlüssel oder `null` = unverändert,
  `""` = gespeicherten Wert entfernen. Antwort wie `GET`; bei Fehlern 400 `ValidationProblem` mit `errors` je Schlüssel.

- `POST …/credentials/generate` mit `{ "key": "Astro:ApiKey" }` erzeugt für ein Feld der Art `Generated` einen neuen Schlüssel.
  Antwort `{ value, fields }`; `value` kommt nur dieses eine Mal, der vorige Schlüssel gilt sofort nicht mehr.

Anzeige-Einstellungen (`GET/PUT /api/plugins/{id}/preferences`, `src/Deneb.Host/Plugins/PreferenceEndpoints.cs`):

- Ein JSON-Objekt je Plugin; den Inhalt legt das Frontend fest, der Host speichert ihn unverändert (unverschlüsselt).
  `GET`: 200 mit dem Objekt, 204 solange nichts gespeichert ist, 404 bei unbekanntem Plugin.
- `PUT` ersetzt das ganze Objekt (nur `application/json`): 400, wenn es kein Objekt ist; 413 über 16 KiB. Antwort 200 mit
  dem gespeicherten Objekt.
- Astro (`AstroSettingsState` in `web/projects/plugin-astro/src/lib/prefs.ts`; der Zeitraum `range` gehört nicht dazu,
  er bleibt je Gerät im Browser):
  `{ "compare": false, "markers": true, "panels": { "guiding": true, … }, "channels": { "pushover": true, "ntfy": true,
  "email": true }, "hfrMax": null, "rmsMax": 0.8, "starsMin": "off" }` – Grenzen: `null` = aus StarMessenger,
  `"off"` = keine Grenzlinie, Zahl = eigener Wert.

- Allgemeine Einstellungen ohne Plugin: `GET/PUT /api/preferences`, gleiche Regeln, Hub-Meldung mit der Id `$general`. Inhalt
  (`GeneralPrefsState` in `web/projects/shell/src/app/settings/general-preferences.ts`): `{ "dimAfterMinutes": 5, "slideshow": false,
  "slideshowAfterMinutes": 5, "slideshowSeconds": 30 }`; `dimAfterMinutes` gilt nur ohne Diashow, `"off"` = nie.

Display am Gerät des Hosts (`src/Deneb.Host/Display/DisplayEndpoints.cs`): `GET /api/display` → `{ "available": true }`, wenn sich die
Helligkeit regeln lässt. `PUT /api/display` mit `{ "level": "Dimmed" }` dunkelt ab, `"Full"` = volle Helligkeit (Diashow), `"Normal"` = die vorherige;
nur vom Gerät selbst, sonst 403.

Diashow (`src/Deneb.Host/Display/SlideshowEndpoints.cs`): `GET /api/slideshow` → `{ "path": "/srv/deneb/bilder", "count": 12 }`.
`GET /api/slideshow/images` → Namen relativ zum Ordner (`["Urlaub/a.jpg"]`), `GET /api/slideshow/image?name=…` → das Bild, 404 bei
unbekanntem Namen; beide nur vom Gerät selbst, sonst 403.

Herunterfahren (`src/Deneb.Host/Power/PowerEndpoints.cs`): `GET /api/power` → `{ "enabled": true, "local": true }`. `POST /api/power/off`
mit `{ "confirm": true }` → 202; 403 von anderen Geräten, 404 ohne `Power:AllowPowerOff`, 500, wenn das System ablehnt.

Live-Updates per SignalR (`/hubs/dashboard`): `PluginUpdated(id)` nach erfolgreichem Abruf (Status, Kachel und
ggf. Detail neu laden), `PluginRefreshFailed(id)` nach einem Fehler (nur Status neu laden, `lastError` anzeigen),
`PluginPreferencesChanged(id)` nach dem Speichern von Anzeige-Einstellungen (`preferences` neu laden).

Die Frontend-Tests (`web/projects/plugin-auto/…/*.spec.ts`, `web/projects/plugin-pv/…/*.spec.ts`,
`web/projects/plugin-calendar/…/*.spec.ts`, `web/projects/plugin-astro/…/*.spec.ts`) rendern diese Dateien.
Ändert sich das Backend-Modell, die Dateien neu erzeugen und die Tests laufen lassen.

Neu erzeugen: Host mit `dotnet run --project src/Deneb.Host` starten, dann die Endpunkte abrufen und
formatiert speichern. Vorher `Toyota__Mode=Fake`, `Fronius__Mode=Fake` und `Wattpilot__Mode=Fake` setzen – im Entwicklungsmodus fragt der
Host sonst das echte Fahrzeug und die echten Anlagen ab. Vor dem Commit prüfen, dass nur Platzhalter enthalten sind.
