# REST-Antworten – Beispiele für das Frontend

Echte Antworten des Hosts im Entwicklungsmodus (Toyota-Fake mit den **anonymisierten** Fixtures aus
`tests/Deneb.Plugins.Auto.Tests/Fixtures/toyota/`). Vorlage für die TypeScript-Typen in Angular.

| Datei | Endpunkt | Typ im Backend |
|---|---|---|
| `plugins.json` | `GET /api/plugins` | `PluginInfo` (`src/Deneb.Host/Plugins/PluginEndpoints.cs`) |
| `auto-tile.json` | `GET /api/plugins/auto/tile` | `AutoTileData` (`src/Deneb.Plugins.Auto/Model/AutoViewModels.cs`) |
| `auto-detail.json` | `GET /api/plugins/auto/detail` | `AutoDetailData` (ebenda) |

Verbindlich sind die C#-Typen; dort steht auch, was jedes Feld bedeutet.

- JSON in camelCase, Enums als String (`"NotCharging"`, `"Charging"`, `"Warning"` …), Zeiten UTC mit Offset.
- Ein Abschnitt ist `null`, solange sein Toyota-Endpunkt noch nie erfolgreich war (z. B. `vehicle`, wenn der
  Vehicle-Status-Pfad fehlt). Welche Teile veraltet sind, steht in `sources` (nur Detail).
- Deutsche Titel kommen für Meldungen, Warnungen und Service-Kategorien vom Backend; feste Zustände
  (verriegelt, lädt, Türnamen wie `"rearBack"`) beschriftet das Frontend.
- Benachrichtigungen sind nach Zeit sortiert (neueste zuerst); die Gruppierung nach Tag in Europe/Berlin macht das Frontend.

Live-Updates per SignalR (`/hubs/dashboard`): `PluginUpdated(id)` nach erfolgreichem Abruf (Status, Kachel und
ggf. Detail neu laden), `PluginRefreshFailed(id)` nach einem Fehler (nur Status neu laden, `lastError` anzeigen).

Die Frontend-Tests (`web/projects/plugin-auto/…/*.spec.ts`) rendern `auto-tile.json` und `auto-detail.json`.
Ändert sich das Backend-Modell, die Dateien neu erzeugen und die Tests laufen lassen.

Neu erzeugen: Host mit `dotnet run --project src/Deneb.Host` starten, dann die drei Endpunkte abrufen und
formatiert speichern. Vor dem Commit prüfen, dass nur Platzhalter enthalten sind.
