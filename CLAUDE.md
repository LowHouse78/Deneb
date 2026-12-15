# Deneb – Raspberry-Pi-Dashboard

Projektübersicht für Claude Code. Projektordner: `C:\Projects\Deneb`

Stand: 15.12.2026 · Sprache der UI: Deutsch · Entwickler-Background: C# / Angular

Ein Raspberry Pi zeigt auf einem 10,1″-Touchdisplay (1920 × 1200) einen Kachel-Startbildschirm.
Jede Kachel ist ein **Plugin** mit eigener Detailansicht. Erste Plugins: **Auto** (Toyota C-HR+, vollelektrisch)
und **Astrosession** (StarMessenger / N.I.N.A.). Weitere Plugins sollen später ohne Umbau des Frameworks dazukommen.

Mockups (Design-Referenz): https://claude.ai/artifact/WtuLJJ98UcoqEYonFj7MkH

## Dateien in diesem Ordner

| Pfad | Inhalt |
|---|---|
| `CLAUDE.md` | diese Übersicht (Entscheidungen, Architektur, Design, API-Mapping, nächste Schritte) |
| `docs/design/` | Screenshots, `tokens.css`, Mockup-Quelltexte, Hinweise zur Umsetzung → `docs/design/README.md` |
| `samples/toyota/` | echte API-Antworten als JSON, je Endpunkt eine Datei → `samples/toyota/README.md` |
| `Deneb.slnx` | Solution (alle Projekte unter `src/` und `tests/`) |
| `src/` | Backend: Host, Plugin-Abstraktionen, Plugins Auto und Astro (siehe Abschnitt 3) |
| `tests/Deneb.Host.Tests/` | xUnit: Registry, REST-API, Polling, SignalR (Host läuft im Speicher) |
| `tests/Deneb.Plugins.Auto.Tests/` | xUnit: Toyota-DTOs, HTTP- und Fake-Client, DI; `Fixtures/toyota/` = **anonymisierte** API-Antworten |
| `global.json`, `Directory.Build.props` | SDK 10.0.x; gemeinsame Projekteinstellungen (net10.0, Nullable, nullable-Warnungen = Fehler) |

**Grundregel: Keine persönlichen Daten ins Repository** – weder VIN (auch nicht Teile), Koordinaten, Adressen,
Namen, E-Mail, Konto-/Fahrzeug-IDs noch Zugangsdaten. Vor jedem Commit prüfen, auch Bilder und Testdaten.

**Vertraulich:** `samples/toyota/` enthält echte VIN und Parkposition. Die JSON-Dateien sind per
`.gitignore` ausgeschlossen, nur die README wird versioniert. Was ins Repo soll (Test-Fixtures,
Fake-Daten), vorher anonymisieren (VIN, Koordinaten, Händlername).
Astro-Design (StarMessenger-Dashboard, Ursprung des Looks): https://claude.ai/artifact/8iao3oXuX6aCasEued4oQh

---

## 1. Bisheriges Vorgehen (Entscheidungslog)

1. **Anforderung**: Framework mit Plugins, Start = Kachelauswahl, Tippen auf Kachel = Detailansicht.
2. **Rückfragen geklärt**:
   - Bedienung: **Touchscreen**
   - Auto-Daten: Akku & Reichweite, Laden, Fahrzeug-Zustand, Klima & Standort
   - Kacheln: **Live-Vorschau** (1–3 Kernwerte je Kachel), nicht nur Icon + Name
   - Look: **wie StarMessenger** (dunkel, gleiche Schriften, roter Nachtmodus systemweit)
3. **Mockups v1** mit Beispieldaten erstellt (Startbildschirm + Autostatus).
4. **Echte API-Antworten** der Toyota-REST-API erhalten → Autostatus auf reale Felder umgebaut.
   Alles, was die API nicht liefert, wurde entfernt (Ladeleistung, Ladeziel, Restladezeit,
   Innentemperatur, Klima-Timer, Reifendruck pro Rad).
5. **Prioritäten des Nutzers**: Ladestatus, Restreichweite, Standort (oben, groß).
   Historische Daten in einem **scrollbaren Bereich**.
6. **Technologie entschieden**: ASP.NET Core (.NET 10) + Angular, Anzeige in Chromium-Kiosk auf Raspberry Pi OS 64-bit.
7. Design ist als **zukünftiges Standard-Design** freigegeben („das sieht gut aus").

---

## 2. Hardware & Zielumgebung

- Raspberry Pi 4 oder 5 (empfohlen ≥ 2 GB RAM; Pi 3 ist Minimum für Chromium, aber knapp)
- Raspberry Pi OS **64-bit** mit Desktop (Wayland/labwc ab Trixie)
- Display 10,1″, **1920 × 1200**, Touch, ca. 224 ppi
- Netzwerk: WLAN; Zugriff auf Internet (Toyota-Cloud) und Heimnetz (N.I.N.A.-PC, Windows)

---

## 3. Architektur

```
Raspberry Pi
├─ Chromium --kiosk  →  http://localhost:5000   (Angular SPA, Touch)
│        ▲  REST (Initialdaten) + SignalR (Push-Updates)
│        │
└─ ASP.NET Core (.NET 10), systemd-Dienst, Kestrel auf localhost
   ├─ Plugin-Host (DI, Registry, Polling je Plugin)
   ├─ Auto-Plugin   → RefreshAsync ruft Toyota-REST-API (Cloud) ab
   ├─ Astro-Plugin  → liest N.I.N.A./StarMessenger im Heimnetz
   └─ SQLite        → Verlauf (Telemetrie-Snapshots, Meldungen-Cache)
```

### Grundsätze
- **Zugangsdaten / Tokens nur im Backend** (Umgebungsvariablen oder Config-Datei mit restriktiven Rechten, `dotnet user-secrets` in der Entwicklung). Angular sieht sie nie.
- Toyota-Endpunkte sind (soweit bekannt) **keine offiziell dokumentierte öffentliche API** → Zugriff in **einer** Client-Klasse kapseln (`ToyotaApiClient`), damit Änderungen nur eine Stelle betreffen.
- **Polling-Intervall 10–15 min.** Das Fahrzeug meldet nur, wenn es aktiv ist (Beispiel: Daten von gestern 18:18). Häufigeres Pollen bringt nichts.
- **Verlauf selbst aufzeichnen**: Bei jedem Abruf Telemetrie-Snapshot (SoC, Reichweiten, Odometer, Ladestatus, Timestamp) in SQLite schreiben. Die API liefert keinen SoC-Verlauf.
- Alle API-Zeitstempel sind **UTC** → in der UI in Europe/Berlin anzeigen.
- UI muss **Datenalter** sichtbar machen (Fahrzeug-Zeitstempel vs. Abrufzeit).

### Plugin-Konzept
**Backend** (umgesetzt, `src/Deneb.Plugins.Abstractions/IDashboardPlugin.cs`):

```csharp
public interface IDashboardPlugin
{
    string Id { get; }                 // "auto", "astro" – Kleinbuchstaben, Ziffern, '-'
    string Name { get; }               // "Toyota C-HR+", "Astrosession"
    TileSize TileSize { get; }         // Large2x2, Wide2x1, Small1x1
    TimeSpan PollInterval { get; }     // > 0, höchstens 1 Tag
    Task RefreshAsync(CancellationToken ct);              // Daten aus der Quelle holen und vorhalten
    Task<object?> GetTileDataAsync(CancellationToken ct);   // null = noch keine Daten
    Task<object?> GetDetailDataAsync(CancellationToken ct);
}
```

- **Polling macht der Host**, nicht das Plugin (`PluginPollingService`): je Plugin eine eigene Schleife,
  `RefreshAsync` sofort beim Start, danach alle `PollInterval` oder früher auf Anforderung.
  Ein Refresh darf höchstens 2 min dauern. Fehler werden protokolliert und als `lastError` gemeldet;
  der nächste Versuch kommt im nächsten Intervall. `Get…DataAsync` liefern nur den vorgehaltenen Stand.
- Plugins sind Singletons und müssen thread-sicher sein (Refresh und Abfragen laufen parallel).
- Registrierung per DI: jedes Plugin bringt eine Erweiterung mit (`services.AddAutoPlugin()`), die
  intern `services.AddDashboardPlugin<AutoPlugin>()` aufruft. Reihenfolge der Registrierung in
  `Program.cs` = Reihenfolge der Kacheln. Doppelte oder ungültige Ids lassen den Start scheitern.
- REST (JSON in camelCase, Enums als String, Zeiten UTC):

| Methode | Pfad | Antwort |
|---|---|---|
| GET | `/api/plugins` | Liste: `id`, `name`, `tileSize`, `pollIntervalSeconds`, `lastRefresh`, `lastAttempt`, `lastError` |
| GET | `/api/plugins/{id}` | ein Eintrag wie oben, sonst 404 |
| GET | `/api/plugins/{id}/tile` | Kacheldaten (200) · 204 solange keine Daten · 404 unbekannt |
| GET | `/api/plugins/{id}/detail` | Detaildaten, Statuscodes wie bei `tile` |
| POST | `/api/plugins/{id}/refresh` | 202, Refresh angestoßen (Refresh-Button); Ergebnis kommt per SignalR |

- `lastRefresh` = „Abgerufen HH:MM“ (Abrufzeit). Fahrzeug-Zeitstempel liefert das Plugin in seinen Daten.
- SignalR-Hub `/hubs/dashboard` sendet `PluginUpdated(pluginId)` nach jedem **erfolgreichen** Refresh.
  Das Frontend lädt dann `/api/plugins/{id}` und `tile` bzw. `detail` neu.
- Unbekannte `/api/…`-Pfade liefern 404; alle anderen Pfade fallen auf `wwwroot/index.html` (Angular-Routing).

**Frontend** – Angular-Workspace:
- App-Shell: Startbildschirm (Kachel-Grid 4 × 2), Router `/` und `/plugin/:id`
- Pro Plugin eine **Angular-Library** mit `TileComponent` + `DetailComponent`
- Kleine Registry mappt `pluginId` → Komponenten. Neue Plugins = Rebuild (bewusst einfacher als Module Federation).
- Nachtmodus global (CSS-Klasse `.night` am Root), Umschalter im Header

### Struktur
```
Deneb/
├─ CLAUDE.md
├─ Deneb.slnx, global.json, Directory.Build.props
├─ src/
│  ├─ Deneb.Host/                  # ASP.NET Core: Program.cs, Plugins/ (Registry, Polling, Endpunkte), Hubs/, wwwroot (Angular-Build, nicht versioniert)
│  ├─ Deneb.Plugins.Abstractions/  # IDashboardPlugin, TileSize, AddDashboardPlugin<T>()
│  ├─ Deneb.Plugins.Auto/          # AutoPlugin (Gerüst), Toyota/ (Client, DTOs); folgt: SQLite-Logging
│  └─ Deneb.Plugins.Astro/         # AstroPlugin (Gerüst)
├─ tests/
│  ├─ Deneb.Host.Tests/            # xUnit + WebApplicationFactory + SignalR-Client
│  └─ Deneb.Plugins.Auto.Tests/    # xUnit, Fixtures/toyota/ (anonymisiert)
├─ web/                            # folgt: Angular-Workspace
│  ├─ projects/shell/
│  ├─ projects/plugin-auto/
│  └─ projects/plugin-astro/
└─ deploy/                         # folgt: systemd-Unit, labwc-Autostart, Kiosk-Skript
```

Plugin-Bibliotheken referenzieren das ASP.NET-Core-Shared-Framework (`<FrameworkReference Include="Microsoft.AspNetCore.App" />`)
statt einzelner `Microsoft.Extensions.*`-Pakete; sie laufen nur im Host.

---

## 4. Design-System (verbindlich)

### Grundregeln für das Display
- Mindestschrift **22 px** (224 ppi, Lesedistanz 0,5–2 m)
- Touch-Flächen **≥ 88 px** (≈ 1 cm)
- Feste Fläche **1920 × 1200**, kein Scrollen der Seite; nur definierte Bereiche scrollen (Verlauf)
- Keine Emojis, Icons als Inline-Stroke-SVG
- `font-variant-numeric: tabular-nums` für alle Zahlen

### Schriften
- Überschriften & große Zahlen: **Space Grotesk** 500/600
- Text: **Inter** 400/500/600
- Fonts lokal ausliefern (Pi kann offline sein)

### Farb-Tokens

| Token | Tag (Standard) | Nachtmodus (nur Rottöne) |
|---|---|---|
| `--bg` | `#0A0E15` | `#000000` |
| `--panel` | `#111723` | `#0C0303` |
| `--panel2` | `#161E2C` | `#150505` |
| `--line` | `#243047` | `#3A1010` |
| `--grid` | `#1A2333` | `#240909` |
| `--text` | `#E7ECF4` | `#FF7466` |
| `--muted` | `#9AA6B8` | `#D45A4C` |
| `--c1` (Akzent) | `#6CB4FF` | `#FF7466` |
| `--c2` (Laden/Orange) | `#F6A04D` | `#B23A2F` |
| `--ok` | `#5FD39A` | `#FF7466` |
| `--warn` | `#FF7A6B` | `#FFD0C8` |
| `--track` | `#1A2231` | `#1E0707` |
| `--onAccent` | `#0A0E15` | `#000000` |

### Maße & Komponenten
- Seiten-Padding: Start 48/64 px, Detail 40/56 px; Kartenradius **28 px**, innere Felder 18 px
- Header 96 px: Uhrzeit 88 px (Space Grotesk), Datum 30 px, Icon-Buttons 88 × 88, Radius 22
- Chips: Höhe 48–56 px, Radius = halbe Höhe, Punkt + Text
- Große Werte: 190–200 px (Ladestand, Reichweite), Einheit 56–72 px in `--muted`
- Alle Tokens als CSS: `docs/design/tokens.css`
- Fortschrittsbalken: Höhe 40 px, Radius 20, Füllung `--ok`
- Warnbanner: Rahmen `--warn`, Hintergrund `--panel2`, Icon + Titel 26 px + Untertitel 22 px
- Segment-Tabs: Höhe 72 px, aktiv = `--text`-Hintergrund mit `--bg`-Schrift

---

## 5. Screens

### 5.1 Startbildschirm (Kachelauswahl)
- Header: Uhrzeit, Datum, „N Plugins aktiv", WLAN-Chip, Nachtmodus, Einstellungen
- Grid **4 Spalten × 2 Zeilen**, Gap 32 px
  - **Auto 2×2**: Name, „Abgerufen HH:MM · Fahrzeug: <Zeit>", Chip Ladestatus, Ladestand groß,
    Restreichweite (mit Klima), Balken, „ohne: X km", 6 Statusfelder
    (Verriegelt · Klima · Hinweise · Geparkt seit · Kilometerstand · Meldungen), „Details ›"
  - **Astro 2×1**: Status-Chip (z. B. „Keine Session"), letzte Nacht, Ziel, Integration, Bilder, Filter
  - **Platzhalter 2×1** (gestrichelt): „Plugin hinzufügen"

### 5.2 Autostatus (Detail)
- Header: Zurück „Übersicht", Titel, „VIN …xxxxxx · Fahrzeug meldete zuletzt <Zeit>" (orange), „Abgerufen HH:MM", Refresh, Nachtmodus
- **Zeile 1 (440 px), drei Karten**: Ladestand | Restreichweite | Standort (Karte + „seit <Zeit>" + Koordinaten)
- **Zeile 2**: Fahrzeug (Warnbanner + 6 Felder 3×2) | **Verlauf** (scrollbar, Tabs „Meldungen" / „Service", Meldungen nach Tag gruppiert)

---

## 6. Toyota-API → UI-Mapping

| Endpunkt | Felder | Verwendung |
|---|---|---|
| `GET /v1/vehicle/electric/status` | `batteryLevel`, `chargingStatus`, `evRange`, `evRangeWithAc`, `lastUpdateTimestamp`, `dcmTimestamp` | Ladestand, Lädt/Lädt nicht, Reichweite ohne/mit Klima, Datenalter |
| `GET /v3/telemetry` | `odometer`, `batteryLevel`, `distanceToEmpty`, `chargingStatus`, `timestamp` | Kilometerstand; Snapshot für SQLite-Verlauf |
| `GET /v1/location` | `vehicleLocation.latitude/longitude`, `displayName` („Last Parked"), `locationAcquisitionDatetime` | Karte, „Zuletzt geparkt seit …" |
| Vehicle-Status (`serviceIdentifier: vehicle-status-service`, **Pfad ergänzen**; Beispiel `vehicle-status.json`) | `doors.*.lockStatus/openStatus` (driver, passenger, rearLeft, rearRight, rearBack, hood), `windows.*`, `lights.*`, `rearSeatReminder`, `lastUpdateTimestamp` | Fahrzeug-Felder Türen/Fenster/Motorhaube/Licht, Rücksitz-Erinnerung |
| `GET /v1/vehiclehealth/status` | `warning[]`: `wngcode`, `wngdesc`, `wngfilterType`, `severity`, `wngdcmtime` | Warnbanner (z. B. TIRW = Reifendruck-Warnsystem), Hinweis-Zähler auf Kachel |
| `GET /v1/vehicle/climate-status` | `payload.status` (`stopped` …) | Klima-Feld (nur Anzeige) |
| `GET /v1/servicehistory/vehicle/summary` | `serviceHistories[]`: `serviceDate`, `serviceCategory`, `serviceProvider`, `mileage` | Verlauf → Tab „Service" (RPR = Reparatur; **VDE vermutlich Fahrzeugübergabe – prüfen**) |
| `GET /v2/notification/history` | `payload[].notifications[]`: `title`, `message`, `messageKey`, `category`, `notificationDate`, `isRead` | Verlauf → Tab „Meldungen" (VIN-Präfix aus `message` entfernen, nach Tag gruppieren) |

`messageKey`-Mapping (bisher gesehen):
- `vehilclestatus_notification_charge_interrupted` (Tippfehler im Original!) → „Ladevorgang unterbrochen", Kategorie Laden, Farbe `--c2`
- `vehiclestatus_alert_door_unlocked_multiple` → „Fahrzeug nicht verriegelt", `--warn`
- `vehiclestatus_alert_door_open_rear_back` → „Heckklappe geöffnet", `--warn`
- `vehiclestatus_alert_door_open_driver` → „Fahrertür geöffnet", `--warn`
- `vehiclestatus_alert_multipleitems` → „Mehrere Fahrzeugwarnungen", `--warn`
- Unbekannte Keys: `title` + bereinigte `message` anzeigen

**Nicht in der API** (nicht anzeigen, bis eine Quelle existiert): Ladeleistung, Ladeziel, Restladezeit,
Innen-/Außentemperatur, Klima-Timer, Reifendruck pro Rad, Adresse zum Standort (wäre Reverse-Geocoding, z. B. OSM/Nominatim, mit Caching).

Base-URL, Authentifizierung (Login/Token-Refresh) und benötigte Header sind **noch zu ergänzen**.

**Auffälligkeiten in den Beispielantworten** (für die DTOs):
- Die meisten Endpunkte liefern `{ status, code, errors, payload }`; Klima und Vehicle-Status liefern
  `status` als Objekt (`messages[]`, `serviceIdentifier`); Benachrichtigungen kommen in einer eigenen Hülle
  (`statusCode`, `headers`, `body`, `payload[]`), Elektro-Status und Service-Historie nur mit `payload`.
- Zahlen als String: `serviceHistories[].mileage` (`"10"`), `warning[].severity` (`"4"`).
- Vehicle-Status meldet `overallWarningCounts: 0`, obwohl `vehiclehealth` eine TIRW-Warnung liefert →
  Hinweis-Zähler auf der Kachel aus `vehiclehealth.warning[]` ableiten.
- Zeitstempel mal mit, mal ohne Millisekunden → als `DateTimeOffset` lesen.
- Elektro-Status enthält zusätzlich `totalRangeWithAc` (bisher nicht verwendet).

### Umsetzung (`src/Deneb.Plugins.Auto/Toyota/`)

- `IToyotaApiClient`: eine Methode je Endpunkt, liefert typisierte DTOs (`Toyota/Dtos/`), Fehler als `ToyotaApiException`
  (mit `Endpoint` und ggf. `StatusCode`; Meldungen enthalten nie Antwortinhalte).
- Gelesen wird nur `payload`; die unterschiedlichen Hüllen sind damit egal. Felder sind nullable, Statuswerte
  bleiben Strings (`"locked"`, `"close"`, `"none"` …); Zahlen in Strings werden als Zahl gelesen.
  Benachrichtigungen kommen als flache Liste (neueste zuerst).
- `ToyotaApiClient` (HTTP) und `FakeToyotaApiClient` (JSON-Dateien, gleiche Dateinamen wie in `samples/toyota/`)
  teilen sich das Lesen (`ToyotaApiClientBase`).
- Konfiguration, Abschnitt `Toyota`:

| Schlüssel | Bedeutung |
|---|---|
| `Mode` | `Live` (Standard, `appsettings.json`) oder `Fake` (`appsettings.Development.json`) |
| `FakeDataPath` | Ordner für `Fake`, relativ zum Content-Root. Entwicklung: die anonymisierten Fixtures; echte Daten lokal per `"../../samples/toyota"` |
| `BaseUrl` | Basisadresse der API (noch unbekannt) |
| `Headers:<Name>` | Header je Anfrage (Token, API-Key …) – **nur** über `dotnet user-secrets --project src/Deneb.Host` oder Umgebungsvariablen (`Toyota__Headers__Authorization`) |
| `Paths:<Endpunkt>` | Pfade, Standard wie in der Tabelle oben; `Paths:VehicleStatus` hat keinen Standard und muss gesetzt werden |
| `Timeout` | Standard 30 s |

- Token-Erneuerung gibt es noch nicht: Header werden unverändert gesendet. Kommt, sobald der Auth-Flow bekannt ist.

---

## 7. Deployment

- Build Backend: `dotnet publish src/Deneb.Host -c Release -r linux-arm64 --self-contained`
- Build Frontend: `ng build` → Ausgabe nach `Deneb.Host/wwwroot`
- Kopieren per `scp`/`rsync`, Start als **systemd-Dienst** (Restart=always), Kestrel nur auf `localhost`
- Kiosk: Chromium `--kiosk --noerrdialogs --disable-infobars http://localhost:5000` über `~/.config/labwc/autostart`
- labwc blendet den Mauszeiger nicht selbst aus → Lösung im Autostart nötig; Bildschirmschoner/Blanking deaktivieren (oder Nacht-Dimmen gezielt steuern)
- Entwicklung unter Windows: Angular im Browser mit Viewport 1920 × 1200 testen
- Backend lokal: `dotnet run --project src/Deneb.Host` (→ http://localhost:5000), Tests: `dotnet test`
- Bis das Angular-Build in `wwwroot` liegt, warnt der Host beim Start „WebRootPath was not found“ – erwartet.
- NuGet: Auf nuget.org ist bereits .NET 11 aktuell. `Microsoft.AspNetCore.*`-/`Microsoft.Extensions.*`-Pakete
  daher mit Version `10.0.x` hinzufügen (`dotnet add package … --version 10.0.14`), sonst NU1202.

---

## 8. Offene Punkte

- [ ] Base-URL, Auth-Flow und Pfad des Vehicle-Status-Endpunkts der Toyota-API dokumentieren
      (Frage an den Nutzer: Mit welchem Werkzeug wurden die Beispielantworten abgerufen? Davon hängt der Auth-Flow ab.)
- [ ] Bedeutung von Service-Kategorie `VDE` klären
- [ ] Kartendarstellung: Offline-Kachel / OSM-Tiles / statisches Bild? (Mockup zeigt stilisierte Karte)
- [ ] Astro-Plugin: Datenquelle festlegen (N.I.N.A. Advanced API oder StarMessenger-Endpunkt), Detailansicht = bestehendes StarMessenger-Design auf 1920 × 1200 anpassen
- [ ] Verlauf: dritter Tab „Ladestand" mit Kurve aus SQLite-Snapshots
- [ ] Nachtmodus automatisch nach Uhrzeit / Dämmerung?
- [ ] Einstellungen-Screen (Plugins ein/aus, Polling-Intervall, Nachtmodus-Zeiten)

## 9. Nächste Schritte (für Claude Code)

1. ~~Solution + Projekte gemäß Struktur anlegen, `IDashboardPlugin` + Registry + SignalR-Hub~~ – erledigt 15.12.2026
   (Git-Repo, `.gitignore`, Polling im Host, REST + SignalR, 29 Tests grün)
2. ~~`ToyotaApiClient` mit typisierten DTOs, `FakeToyotaApiClient`, anonymisierte Fixtures~~ – erledigt 15.12.2026
   (43 Tests; `ToyotaFixturesTests` schlägt an, sobald eine gültige VIN oder echte Koordinaten in den Fixtures landen)
3. `AutoPlugin.RefreshAsync` (Polling übernimmt der Host, kein eigener BackgroundService) + SQLite-Snapshot-Logging.
   Endpunkte einzeln abrufen und Teilausfälle tolerieren (z. B. Vehicle-Status ohne konfigurierten Pfad):
   Kachel/Detail zeigen, was da ist; nur wenn nichts geht, schlägt der Refresh fehl.
   Aufbereitung für die UI hier: `messageKey`-Mapping, VIN-Präfix aus `message` entfernen, Hinweis-Zähler aus `vehiclehealth`
4. Angular-Workspace: Shell mit `docs/design/tokens.css`, Startbildschirm, Auto-Kachel + Auto-Detail nach `docs/design/screenshots/` und `docs/design/mockups/`
5. Kiosk-/systemd-Dateien unter `deploy/`
