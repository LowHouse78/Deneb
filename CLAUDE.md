# Deneb – Raspberry-Pi-Dashboard

Projektübersicht für Claude Code. Projektordner: `C:\Projects\Deneb`

Stand: 15.12.2026 · Sprache der UI: Deutsch · Entwickler-Background: C# / Angular

Ein Raspberry Pi zeigt auf einem 10,1″-Touchdisplay (1920 × 1200) einen Kachel-Startbildschirm.
Jede Kachel ist ein **Plugin** mit eigener Detailansicht. Plugins: **Auto** (Toyota C-HR+, vollelektrisch),
**Photovoltaik** (zwei Fronius-Wechselrichter, Akku) und **Astrosession** (StarMessenger / N.I.N.A.).
Weitere Plugins sollen später ohne Umbau des Frameworks dazukommen.

Mockups (Design-Referenz): https://claude.ai/artifact/WtuLJJ98UcoqEYonFj7MkH

## Dateien in diesem Ordner

| Pfad | Inhalt |
|---|---|
| `CLAUDE.md` | diese Übersicht (Entscheidungen, Architektur, Design, API-Mapping, nächste Schritte) |
| `docs/design/` | Screenshots, `tokens.css`, Mockup-Quelltexte, Hinweise zur Umsetzung → `docs/design/README.md` |
| `docs/api/` | Beispiel-JSON von `/api/plugins`, Auto-Kachel und Auto-Detail (anonymisiert) → `docs/api/README.md` |
| `web/` | Angular-Workspace (Shell, Core, Plugin-Libraries) → `web/README.md` |
| `samples/toyota/` | echte API-Antworten als JSON, je Endpunkt eine Datei → `samples/toyota/README.md` |
| `samples/fronius/` | echte Antworten der Fronius Solar API beider Datamanager → `samples/fronius/README.md` |
| `Deneb.slnx` | Solution (alle Projekte unter `src/` und `tests/`, dazu `web/Deneb.Web.esproj` für Visual Studio) |
| `src/` | Backend: Host, Plugin-Abstraktionen, Plugins Auto und Astro (siehe Abschnitt 3) |
| `tests/Deneb.Host.Tests/` | xUnit: Registry, REST-API, Polling, SignalR (Host läuft im Speicher) |
| `tests/Deneb.Plugins.Auto.Tests/` | xUnit: Toyota-DTOs, HTTP- und Fake-Client, DI; `Fixtures/toyota/` = **anonymisierte** API-Antworten |
| `tests/Deneb.Plugins.Pv.Tests/` | xUnit: Fronius-Client, Berechnungen, Verlauf, DI; `Fixtures/fronius/` = **anonymisierte** Antworten |
| `global.json`, `Directory.Build.props` | SDK 10.0.x; gemeinsame Projekteinstellungen (net10.0, Nullable, nullable-Warnungen = Fehler) |

**Grundregel: Keine persönlichen Daten ins Repository** – weder VIN (auch nicht Teile), Koordinaten, Adressen,
Namen, E-Mail, Konto-/Fahrzeug-IDs noch Zugangsdaten. Vor jedem Commit prüfen, auch Bilder und Testdaten.

**Vertraulich:** `samples/toyota/` enthält echte VIN und Parkposition, `samples/fronius/` Seriennummern und den
Anlagennamen. Die JSON-Dateien sind per `.gitignore` ausgeschlossen, nur die READMEs werden versioniert. Was ins Repo soll (Test-Fixtures,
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
8. **PV-Plugin** (17.12.2026): Solar.web hat zwar eine Query API, die ist aber nur für Geschäftspartner und kostenpflichtig →
   stattdessen die **lokale Fronius Solar API v1** (JSON, ohne Anmeldung) beider Datamanager im Heimnetz.
   Zwei Wechselrichter: Hybrid mit Akku und Zähler am Netzanschluss, dazu ein reiner Einspeise-Wechselrichter.
9. **Zugriff aus dem Heimnetz** (17.12.2026): Der Host lauscht auf allen Adressen (Port 5000), jedes Gerät im Heimnetz
   bekommt dieselbe Oberfläche, auf die Fenstergröße skaliert. Keine Anmeldung → nur im Heimnetz, von unterwegs per VPN,
   nie per Portfreigabe im Router.
10. **Laufleistung** (17.12.2026): Kontingent 15.000 km je Vertragsjahr ab 01.12.2026, je Monat ein Zwölftel, ab 80 % rot
    (konfigurierbar unter `Auto:Mileage`, Einstellungen-UI folgt). Auf der Auto-Kachel ist das die wichtigste Information:
    Die 6 Statusfelder wurden dafür entfernt.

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
│        ▲  REST (Initialdaten) + SignalR (Push-Updates)       andere Geräte im Heimnetz → http://<Pi>:5000
│        │
└─ ASP.NET Core (.NET 10), systemd-Dienst, Kestrel auf Port 5000 (alle Adressen)
   ├─ Plugin-Host (DI, Registry, Polling je Plugin)
   ├─ Auto-Plugin   → RefreshAsync ruft Toyota-REST-API (Cloud) ab
   ├─ PV-Plugin     → Fronius Solar API v1 beider Datamanager im Heimnetz (alle 15 s)
   ├─ Astro-Plugin  → liest N.I.N.A./StarMessenger im Heimnetz
   └─ SQLite        → Verlauf (Auto: Telemetrie-Snapshots; PV: 5-Minuten-Mittel)
```

### Grundsätze
- **Zugangsdaten / Tokens nur im Backend** (Umgebungsvariablen oder Config-Datei mit restriktiven Rechten, `dotnet user-secrets` in der Entwicklung). Angular sieht sie nie.
- **Keine Anmeldung in der App**: Wer den Host erreicht, sieht alle Daten (auch den Standort des Autos) und kann einen
  Refresh auslösen. Daher nur im Heimnetz erreichbar machen; von unterwegs per VPN (WireGuard, Tailscale).
- Mehrere Browser gleichzeitig sind kein Problem: Abgerufen wird nur im Host, alle Clients bekommen denselben Stand per SignalR.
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
- SignalR-Hub `/hubs/dashboard` sendet `PluginUpdated(pluginId)` nach jedem **erfolgreichen** Refresh
  (Frontend lädt `/api/plugins/{id}` und `tile` bzw. `detail` neu) und `PluginRefreshFailed(pluginId)` nach einem
  fehlgeschlagenen (Frontend lädt nur `/api/plugins/{id}` → `lastError`; beendet die Refresh-Anzeige).
- Unbekannte `/api/…`-Pfade liefern 404; alle anderen Pfade fallen auf `wwwroot/index.html` (Angular-Routing).

**Frontend** (umgesetzt, `web/`, Angular 21, zoneless, Signals, Vitest):
- `projects/shell`: App-Shell, Router `/` (Startbildschirm, Kachel-Grid 4 × 2), `/plugin/:id` (Detailansicht) und
  `/settings` bzw. `/settings/:id` (Einstellungen, siehe 5.4).
  Die Oberfläche ist eine feste Bühne von 1920 × 1200 px; `stage.ts` skaliert sie per `transform` ins Browserfenster
  (ganz sichtbar, Seitenverhältnis bleibt, Rand in `--bg`). Auf dem Kiosk-Display ist der Faktor genau 1.
  Kacheln stehen in einem Link auf die Detailansicht; freie Rasterzellen (≥ 2) füllt der Platzhalter „Plugin hinzufügen“.
- `projects/core` (`@deneb/core`): `DashboardStore` (Plugin-Liste, Kachel-/Detaildaten, Reload bei Hub-Meldungen,
  ältere Antworten überschreiben keine neueren), `DashboardHub` (SignalR, verbindet sich nach Abbruch selbst wieder
  und lädt dann alles neu), `DashboardApi`, `ThemeService` (Nachtmodus, in `localStorage`), `Clock`, Formate
  (`format.ts`, immer Europe/Berlin) und UI-Grundelemente (`dn-icon`, `dn-chip`, `dn-tile-header`, `dn-detail-header`,
  `dn-progress-bar`, `dn-night-toggle`). Globale Styles + Tokens: `projects/core/src/styles/deneb.css`.
- Pro Plugin eine **Angular-Library** (`@deneb/plugin-auto`, `@deneb/plugin-pv`, `@deneb/plugin-astro`) mit Kachel- und
  Detail-Komponente, beide mit den Inputs `info` (PluginInfo) und `data` (Daten oder `null`), dazu optional `icon` und eine
  Einstellungen-Komponente `settings` (nur Input `info`) für die Einstellungen-Ansicht. Registrierung in
  `projects/shell/src/app/app.config.ts` über `provideDashboardPlugins(AUTO_PLUGIN, PV_PLUGIN, ASTRO_PLUGIN)`.
  Neue Plugins = Rebuild (bewusst einfacher als Module Federation). Ohne registrierte Oberfläche zeigt die Shell eine Ersatzkachel.
- Libraries werden **aus dem Quelltext** in die Shell kompiliert (tsconfig-Pfade auf `src/public-api.ts`, kein ng-packagr).
- Header: Uhr, Datum, „N Plugins aktiv“, Verbindungs-Chip (`navigator.onLine` + Hub-Status: „WLAN“ / „Dienst getrennt“ /
  „Offline“), Nachtmodus, Einstellungen (Zahnrad, führt auf `/settings`).

### Struktur
```
Deneb/
├─ CLAUDE.md
├─ Deneb.slnx, global.json, Directory.Build.props
├─ src/
│  ├─ Deneb.Host/                  # ASP.NET Core: Program.cs, Plugins/ (Registry, Polling, Endpunkte), Hubs/, wwwroot (Angular-Build, nicht versioniert)
│  ├─ Deneb.Plugins.Abstractions/  # IDashboardPlugin, TileSize, AddDashboardPlugin<T>()
│  ├─ Deneb.Plugins.Auto/          # AutoPlugin, Toyota/ (Client, DTOs), Mapping/, Model/ (Kachel/Detail), History/ (SQLite)
│  ├─ Deneb.Plugins.Pv/            # PvPlugin, Fronius/ (Client, DTOs), Mapping/, Model/, History/ (5-Minuten-Mittel, SQLite)
│  └─ Deneb.Plugins.Astro/         # AstroPlugin (Gerüst)
├─ tests/
│  ├─ Deneb.Host.Tests/            # xUnit + WebApplicationFactory + SignalR-Client
│  ├─ Deneb.Plugins.Auto.Tests/    # xUnit, Fixtures/toyota/ (anonymisiert)
│  └─ Deneb.Plugins.Pv.Tests/      # xUnit, Fixtures/fronius/ (anonymisiert)
├─ web/                            # Angular-Workspace (npm), Build-Ausgabe → src/Deneb.Host/wwwroot
│  ├─ Deneb.Web.esproj             # macht web/ in Visual Studio sichtbar; dotnet build/test ruft kein npm auf
│  ├─ projects/shell/              # App, Startbildschirm, Detail-Route, Einstellungen, Proxy-Konfiguration
│  ├─ projects/core/               # @deneb/core: Store, Hub, API, Formate, UI-Bausteine, styles/deneb.css
│  ├─ projects/plugin-auto/        # @deneb/plugin-auto: Kachel + Detail (Karten in lib/detail/)
│  ├─ projects/plugin-pv/          # @deneb/plugin-pv: Kachel + Detail (Karten und Tageskurve in lib/detail/)
│  └─ projects/plugin-astro/       # @deneb/plugin-astro: Gerüst
└─ deploy/                         # folgt: systemd-Unit, labwc-Autostart, Kiosk-Skript
```

Plugin-Bibliotheken referenzieren das ASP.NET-Core-Shared-Framework (`<FrameworkReference Include="Microsoft.AspNetCore.App" />`)
statt einzelner `Microsoft.Extensions.*`-Pakete; sie laufen nur im Host.

---

## 4. Design-System (verbindlich)

### Grundregeln für das Display
- Mindestschrift **22 px** (224 ppi, Lesedistanz 0,5–2 m)
- Touch-Flächen **≥ 88 px** (≈ 1 cm)
- Feste Fläche **1920 × 1200**, kein Scrollen der Seite; nur definierte Bereiche scrollen (Verlauf).
  Andere Bildschirme zeigen dieselbe Fläche skaliert (kein eigenes Handy-Layout); Maße daher immer für 1920 × 1200 planen.
  Zeigerpositionen immer relativ zu `getBoundingClientRect()` rechnen, nie mit festen Pixeln (wegen der Skalierung).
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
- Alle Tokens als CSS: Referenz `docs/design/tokens.css`, im Code gilt `web/projects/core/src/styles/deneb.css` (bei Änderungen beide anpassen)
- Fortschrittsbalken: Höhe 40 px, Radius 20, Füllung `--ok`
- Warnbanner: Rahmen `--warn`, Hintergrund `--panel2`, Icon + Titel 26 px + Untertitel 22 px
- Segment-Tabs: Höhe 72 px, aktiv = `--text`-Hintergrund mit `--bg`-Schrift

---

## 5. Screens

### 5.1 Startbildschirm (Kachelauswahl)
- Header: Uhrzeit, Datum, „N Plugins aktiv", WLAN-Chip, Nachtmodus, Einstellungen
- Grid **4 Spalten × 2 Zeilen**, Gap 32 px
  - **Auto 2×2**: Name, „Abgerufen HH:MM · Fahrzeug: <Zeit>", Chip Ladestatus, Ladestand groß,
    Restreichweite (mit Klima), Balken, „ohne: X km", darunter **Laufleistung**: Jahr | Monat nebeneinander
    (Prozent 72 px, Balken, „491 von 15.000 km“, „noch 14.509 km“; ab 80 % rot), „Details ›".
    Ohne `Auto:Mileage:StartDate` bleibt der untere Teil leer. Die früheren 6 Statusfelder (Verriegelt · Klima ·
    Hinweise · Geparkt seit · Kilometerstand · Meldungen) sind entfallen – sie stehen in der Detailansicht.
  - **PV 2×1**: „Abgerufen HH:MM · heute X kWh", Chip Netz (Speist ein / Netzbezug / Ausgeglichen),
    PV-Leistung groß, daneben Hausverbrauch, Netz, Akku
  - **Astro 2×1**: Status-Chip (z. B. „Keine Session"), letzte Nacht, Ziel, Integration, Bilder, Filter
  - **Platzhalter 2×1** (gestrichelt): „Plugin hinzufügen" – nur bei ≥ 2 freien Zellen, mit Auto + PV + Astro ist das Raster voll

### 5.2 Autostatus (Detail)
- Header: Zurück „Übersicht", Titel, „VIN …xxxxxx · Fahrzeug meldete zuletzt <Zeit>" (orange), „Abgerufen HH:MM", Refresh, Nachtmodus
- **Zeile 1 (440 px), drei Karten**: Ladestand | Restreichweite | Standort (Karte + „seit <Zeit>" + Koordinaten)
- **Zeile 2**: Fahrzeug (Warnbanner + 6 Felder 3×2, 810 px) | **Laufleistung** (350 px, nur wenn konfiguriert) |
  **Verlauf** (Rest; scrollbar, Tabs „Meldungen" / „Service", Meldungen nach Tag gruppiert; ist die Karte schmal,
  steht der Untertitel unter den Tabs)
- **Laufleistung**: Vertragsjahr („Jahr“) und Vertragsmonat („Dezember“) je mit Prozent, Balken, „491 von 1.250 km“,
  „noch 759 km“ bzw. „150 km zu viel“. Ab `WarnAtPercent` (80 %) werden Balken, Prozent und Rest `--warn`.
  Fehlt der Kilometerstand zu Beginn des Zeitraums im Verlauf, zählt sie ab der ersten Meldung („gezählt ab 14.12.“).

### 5.3 Photovoltaik (Detail)
- Header: Zurück, Titel, „2 Anlagen · Messwerte von <Zeit>", nicht erreichbare Anlagen in `--warn`, Abgerufen, Refresh, Nachtmodus
- **Zeile 1 (400 px), vier Karten**: Erzeugung (je Anlage, heute) | Hausverbrauch (Autarkie, Eigenverbrauch jetzt) |
  Netz (Bezug/Einspeisung heute) | Akku (Ladestand, Balken, Leistung, Kapazität, Zelltemperatur oder abweichende Betriebsart)
- **Zeile 2**: **Tagesverlauf** (0–24 Uhr, Erzeugung als Fläche in `--c2`, Hausverbrauch als Linie in `--c1`,
  Tagessummen darüber, Antippen zeigt die Werte eines 5-Minuten-Abschnitts) | **Anlagen** (Zustand, PV jetzt, Heute, Gesamt)

### 5.4 Einstellungen
- Erreichbar über den Zahnrad-Button rechts im Header des Startbildschirms (nach WLAN-Chip und Nachtmodus).
- Header: Zurück „Übersicht", Titel „Einstellungen", Untertitel, Nachtmodus (kein Refresh, gehört zu keinem Plugin).
- **Links (480 px)**: aktive Plugins in Kachel-Reihenfolge, je Icon + Name, Zeile 104 px hoch; gewählt = `--text`-Hintergrund
  mit `--bg`-Schrift (wie Segment-Tabs). Antippen ersetzt die URL (`/settings/<id>`), damit „Zurück“ nicht durch alle Plugins geht.
  Ohne Id ist das erste Plugin gewählt.
- **Rechts**: Konfiguration des gewählten Plugins – „Allgemein“ (Kachelgröße, Abrufintervall, letzter Abruf bzw.
  „fehlgeschlagen“ in `--warn`; aus `/api/plugins`, nur Anzeige) und „Plugin-Einstellungen“ = die Komponente aus
  `DashboardPluginUi.settings`; fehlt sie, steht dort „Für <Name> gibt es noch keine Einstellungen.“ Der Bereich scrollt.
- Stand 17.12.2026: Gerüst, noch kein Plugin hat eigene Einstellungen; Speichern (Backend-Endpunkte) folgt mit den ersten Inhalten.

---

## 6. Toyota-API → UI-Mapping

| Endpunkt | Felder | Verwendung |
|---|---|---|
| `GET /v1/vehicle/electric/status` | `batteryLevel`, `chargingStatus`, `evRange`, `evRangeWithAc`, `lastUpdateTimestamp`, `dcmTimestamp` | Ladestand, Lädt/Lädt nicht, Reichweite ohne/mit Klima, Datenalter |
| `GET /v3/telemetry` | `odometer`, `batteryLevel`, `distanceToEmpty`, `chargingStatus`, `timestamp` | Kilometerstand; Snapshot für SQLite-Verlauf |
| `GET /v1/location` | `vehicleLocation.latitude/longitude`, `displayName` („Last Parked"), `locationAcquisitionDatetime` | Karte, „Zuletzt geparkt seit …" |
| `GET /v1/vehicle/status` (`serviceIdentifier: vehicle-status-service`; Beispiel `vehicle-status.json`) | `doors.*.lockStatus/openStatus` (driver, passenger, rearLeft, rearRight, rearBack, hood), `windows.*`, `lights.*`, `rearSeatReminder`, `lastUpdateTimestamp` | Fahrzeug-Felder Türen/Fenster/Motorhaube/Licht, Rücksitz-Erinnerung |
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

Die Endpunkte sind die der **MyToyota-App** (Toyota Connected Europe); Anmeldung und Header wie im Open-Source-Projekt
pytoyoda (übernommen aus dem lokalen Testprojekt `C:\Projects\ToyotaApiTest`):

- Basisadresse `https://ctpa-oneapi.tceu-ctp-prd.toyotaconnectedeurope.io`, Fahrzeugliste `GET /v2/vehicle/guid` (liefert die VIN).
- Anmeldung bei `https://b2c-login.toyota-europe.com` (ForgeRock, Realm `tme`): `POST …/authenticate` mit Benutzername und
  Passwort im Callback-Dialog → `tokenId`; `GET …/authorize` mit Cookie `iPlanetDirectoryPro` → 302 mit `code`;
  `POST …/access_token` (Client `oneapp`) → `access_token`, `refresh_token`, `id_token` (Claim `uuid`). Erneuerung per
  `grant_type=refresh_token`, bei Fehlschlag neue Anmeldung.
- Header je Anfrage: `Authorization: Bearer …`, `x-api-key`, `x-guid` (uuid), `x-client-ref` (HMAC-SHA256 der uuid mit der
  App-Version als Schlüssel), `x-appversion`, `x-osname: Android`, `x-osversion`, `x-channel: ONEAPP`, `x-brand`, `x-region`,
  `vin`, `User-Agent: okhttp/4.10.0`.
- **Änderung 16.12.2026:** Das API-Gateway verlangt `x-osname` (sonst 403 `APIGW-403` „Missing required field“) und weist
  App-Versionen unter 2.26.1 ab („… is not allowed“). Die Anmeldung war nicht betroffen. Quelle: pytoyoda Issue #378 / PR #379.
  Kommt die Meldung wieder, `Toyota:AppVersion` auf die aktuelle Version der MyToyota-App setzen.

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
| `Mode` | `Live` (Standard, auch in der Entwicklung) oder `Fake` (Dateien statt API; die Host-Tests setzen `Fake` mit den anonymisierten Fixtures) |
| `FakeDataPath` | Ordner für `Fake`, relativ zum Content-Root. Entwicklung: die anonymisierten Fixtures; echte Daten lokal per `"../../samples/toyota"` |
| `Username`, `Password` | MyToyota-Konto – **nur** über `dotnet user-secrets --project src/Deneb.Host` bzw. Umgebungsvariablen (`Toyota__Password`) |
| `ApiKey` | `x-api-key` der App – ebenfalls nur lokal (user-secrets / Umgebungsvariable), Wert siehe Testprojekt |
| `Vin` | optional; leer = erstes Fahrzeug des Kontos. Wenn gesetzt, nur lokal |
| `BaseUrl`, `LoginUrl` | Basisadressen von API und Anmeldung (Standard wie oben) |
| `Brand`, `AppVersion`, `Region` | `T`, `2.26.1`, `EU` – `AppVersion` erhöhen, wenn Toyota die Version abweist (403 „… is not allowed“) |
| `OsName`, `OsVersion` | `Android`, `14` (Header `x-osname`, `x-osversion`) |
| `Headers:<Name>` | zusätzliche Header je Anfrage, überschreiben die Standard-Header |
| `Paths:<Endpunkt>` | Pfade, Standard wie in der Tabelle oben, dazu `Paths:Vehicles` |
| `Timeout`, `LoginRetryDelay` | Standard 30 s bzw. 10 min |

- Anmeldung in `Toyota/ToyotaSession.cs` (`IToyotaSession`): eine Anmeldung für alle parallelen Abrufe, Token-Erneuerung
  60 s vor Ablauf, bei HTTP 401 einmal erneuern und wiederholen. Nach abgelehnter Anmeldung (falsches Passwort, fehlende
  Zugangsdaten) 10 min Pause (`LoginRetryDelay`), damit das Konto nicht gesperrt wird; nach Netzwerkfehlern 1 min.
  Fehlermeldungen enthalten nie Zugangsdaten oder Antwortinhalte; die VIN wird nicht protokolliert.

### AutoPlugin (`src/Deneb.Plugins.Auto/`)

- `RefreshAsync` ruft alle 8 Endpunkte parallel ab. Fällt einer aus, bleibt sein letzter Stand erhalten
  (`Mapping/AutoSourceData`), der Fehler steht in `detail.sources`. Nur wenn **alle** ausfallen, schlägt der
  Refresh fehl (→ `lastError` im Host). `fetchedAt` = letzter erfolgreicher Abruf irgendeines Endpunkts.
- Kachel- und Detaildaten (`Model/AutoViewModels.cs`) werden je Refresh neu berechnet (`Mapping/AutoViewBuilder`).
  Beispiele und Regeln für das Frontend: `docs/api/`.
- Übersetzungen der API-Codes in `Mapping/AutoLabels.cs` (messageKey, Warn-Codes, Warn-Kategorien,
  Service-Kategorien). Unbekannte Codes fallen auf die API-Texte zurück; VIN-Präfixe werden aus Meldungen entfernt.
- Zustände: Unbekannte Werte zählen als unverriegelt/offen/an – lieber eine Warnung zu viel als eine zu wenig.
- Verlauf: `History/SqliteTelemetrySnapshotStore`, Tabelle `telemetry_snapshot`, **ein Eintrag je Fahrzeugmeldung**
  (Schlüssel = Fahrzeug-Zeitstempel, Duplikate werden ignoriert). Geschrieben wird nur, wenn Elektro-Status oder
  Telemetrie frisch abgerufen wurden. Ein Fehler beim Schreiben wird protokolliert, die Anzeige läuft weiter.
  Schema-Version in `PRAGMA user_version` (aktuell 1).
- **Laufleistung** (`Mapping/MileageBuilder`, berechnet in `AutoPlugin` nach dem Verlaufseintrag): Vertragsjahre und
  -monate ab `Mileage:StartDate` (Kalendertage in Europe/Berlin; Monate immer vom Starttag aus gezählt, bei Start am 1.
  = Kalendermonat), Monatskontingent = Jahr / 12. Gefahren = aktueller Kilometerstand − Stand zu Beginn des Zeitraums:
  am Starttag `StartOdometerKm`, sonst die letzte Meldung vor Mitternacht aus dem Verlauf
  (`ITelemetrySnapshotStore.FindOdometerAsync`; ersatzweise die erste danach → `countedFrom` später als `start`).
  Prozent abgerundet, `warning` ab `WarnAtPercent`. Lesefehler im Verlauf: nur der betroffene Zeitraum fehlt.
- Konfiguration, Abschnitt `Auto`: `PollInterval` (Standard 15 min), `DatabasePath` (Standard `data/auto.db`,
  relativ zum Content-Root; auf dem Pi besser absolut, z. B. `/var/lib/deneb/auto.db`), dazu `Mileage`
  (in `appsettings.json`, ungültige Werte lassen den Start scheitern):

| Schlüssel | Bedeutung |
|---|---|
| `Mileage:StartDate` | Erster Tag des ersten Vertragsjahres, z. B. `2026-12-01`. Leer = keine Laufleistungs-Karte |
| `Mileage:AnnualLimitKm` | erlaubte km je Vertragsjahr (Standard 15000); je Monat ein Zwölftel |
| `Mileage:WarnAtPercent` | ab diesem Anteil rot (Standard 80, 1–100) |
| `Mileage:StartOdometerKm` | Kilometerstand am Starttag (hier 0: Übergabe am 03.12.2026 mit 0 km). Leer = erste Meldung im Verlauf |

---

## 6a. Fronius Solar API → PV-Plugin (`src/Deneb.Plugins.Pv/`)

Lokale **Fronius Solar API v1** (HTTP, JSON, keine Anmeldung) auf jedem Datamanager. Zwei Anlagen, je ein Datamanager:

| Id | Gerät | Besonderheit |
|---|---|---|
| `hybrid` | Hybrid-Wechselrichter 9,92 kWp (DT 99), Datamanager | Smart Meter am Netzanschluss, Akku LG Chem RESU H (9,8 kWh) |
| `wr2` | Wechselrichter 4,96 kWp (DT 126), Datamanager-Karte | `produce-only`, kein Zähler, kein Akku; `GetStorageRealtimeData` → 404 |

| Endpunkt | Felder | Verwendung |
|---|---|---|
| `GET /solar_api/v1/GetPowerFlowRealtimeData.fcgi` | `Site.P_PV`, `P_Grid`, `P_Akku`, `E_Day/E_Year/E_Total`, `Meter_Location`; `Inverters.*.P`, `SOC`, `Battery_Mode`, `E_Day…` | alle Live-Werte, Erträge; bei jedem Abruf |
| `GET /solar_api/v1/GetInverterInfo.cgi` | `DT`, `StatusCode`, `ErrorCode`, `PVPower` (Nennleistung) | Zustand der Wechselrichter, kWp; alle 5 min |
| `GET /solar_api/v1/GetStorageRealtimeData.cgi?Scope=System` | `Controller.Capacity_Maximum`, `Temperature_Cell`, `Details.Manufacturer/Model` | Akku-Karte; alle 5 min, nur wenn der Power-Flow einen Akku zeigt |

- Hülle `{ Head: { Status: { Code, Reason }, Timestamp }, Body: { Data } }`; `Code ≠ 0` gilt als Fehler. Gelesen wird nur
  `Body.Data`. Seriennummern, `UniqueID` und `CustomName` (enthält den Anlagennamen) werden nie gelesen.
- Vorzeichen: `P_Grid` + = Bezug, − = Einspeisung; `P_Akku` + = Entladen, − = Laden; `Inverters.*.P` < 0 = der
  Wechselrichter nimmt Wechselstrom auf (Akku lädt aus dem Netz). Nachts sind viele Werte `null` → als 0 behandeln.
- **Hausverbrauch = `P_Grid` (Zähler) + Σ `Inverters.*.P` aller Anlagen**, nicht `P_Load`: Der Hybrid-Datamanager kennt
  `wr2` nicht und rechnet dessen Einspeisung als negativen Verbrauch heraus (`P_Load` wäre zu klein oder sogar positiv).
  Autarkie = 1 − Bezug / Verbrauch, Eigenverbrauch = 1 − Einspeisung / Erzeugung.
- Uhren der Geräte gehen unterschiedlich (Hybrid ca. 3 min vor) → Zeitpunkt der Messung ist unsere Abrufzeit.
- Eine Anlage gilt als erreichbar bis `StaleAfter` nach ihrem letzten erfolgreichen Power-Flow (überbrückt einzelne
  Aussetzer, der Hybrid hängt am WLAN). Fehlt eine, enthalten die Summen nur die übrigen (`complete: false`).
  Erst wenn keine erreichbar ist, schlägt der Refresh fehl. Tages-/Jahreszähler zählen nur, wenn der letzte Abruf
  am selben Tag bzw. im selben Jahr (Berlin) lag.
- **Verlauf**: Die Live-Werte werden zu 5-Minuten-Mitteln zusammengefasst (`History/PowerBucketAccumulator`), abgeschlossene
  Abschnitte in SQLite gespeichert (`History/SqlitePowerHistoryStore`, Tabelle `power_sample`, `PRAGMA user_version` = 1).
  Beim Start werden die Abschnitte des Tages geladen; Tagesenergien im Verlauf werden daraus berechnet. Lücken (Dienst
  aus) bleiben Lücken. Schreib-/Lesefehler werden protokolliert, die Anzeige läuft weiter.
- Übersetzungen (`Mapping/PvLabels.cs`): `Battery_Mode` → Deutsch (unbekannte Werte unverändert), `StatusCode` → Zustand
  (0–6 Start, 7 Betrieb, 8 Standby, 9 Update, 10 Fehler).

Konfiguration, Abschnitt `Fronius`:

| Schlüssel | Bedeutung |
|---|---|
| `Mode` | `Live` (Standard, auch in `appsettings.Development.json`: der Entwicklungsrechner steht im Heimnetz) oder `Fake` (liest Dateien statt der Geräte; die Host-Tests setzen `Fake` mit den anonymisierten Fixtures) |
| `FakeDataPath` | Ordner für `Fake`, relativ zum Content-Root, darin je Anlage ein Unterordner `<Id>/`. Entwicklung: die Fixtures; echte Dateien lokal: `"../../samples/fronius"` |
| `Systems:<n>:Id` / `Name` / `BaseUrl` | Anlagen in Anzeige-Reihenfolge; Id wie Plugin-Ids, eindeutig; `BaseUrl` nur bei `Live` Pflicht |
| `Timeout` | je Anfrage, Standard 10 s |

Die beiden Adressen im Heimnetz stehen in `appsettings.json` (private IPs, keine Zugangsdaten). Ändern sie sich,
dort anpassen oder per Umgebungsvariable überschreiben (`Fronius__Systems__0__BaseUrl`). Am besten im Router feste
Adressen für beide Datamanager vergeben.

Abschnitt `Pv`: `PollInterval` (Standard 15 s), `DeviceInfoInterval` (5 min), `StaleAfter` (2 min),
`DatabasePath` (Standard `data/pv.db`; auf dem Pi z. B. `/var/lib/deneb/pv.db`).

---

## 7. Deployment

- Build Backend: `dotnet publish src/Deneb.Host -c Release -r linux-arm64 --self-contained`
- Build Frontend: `ng build` → Ausgabe nach `Deneb.Host/wwwroot`
- Kopieren per `scp`/`rsync`, Start als **systemd-Dienst** (Restart=always), Kestrel auf Port 5000 aller Adressen
  (`Urls` in `appsettings.json`: `http://*:5000`), damit andere Geräte im Heimnetz zugreifen können. Nur `localhost`:
  `Urls=http://localhost:5000` per Umgebungsvariable. Nie per Portfreigabe ins Internet (keine Anmeldung).
- Zugangsdaten auf dem Pi als Umgebungsvariablen (`Toyota__Username`, `Toyota__Password`, `Toyota__ApiKey`) in einer
  `EnvironmentFile` mit Rechten 600, nicht in `appsettings.json`
- Kiosk: Chromium `--kiosk --noerrdialogs --disable-infobars http://localhost:5000` über `~/.config/labwc/autostart`
- labwc blendet den Mauszeiger nicht selbst aus → Lösung im Autostart nötig; Bildschirmschoner/Blanking deaktivieren (oder Nacht-Dimmen gezielt steuern)
- Entwicklung unter Windows: Angular im Browser mit Viewport 1920 × 1200 testen (kleinere Fenster zeigen die Fläche verkleinert)
- Windows: Beim ersten Start fragt die Firewall, ob der Host im Netz erreichbar sein darf → für **private Netzwerke**
  zulassen. Sonst einmalig in einer Administrator-PowerShell:
  `New-NetFirewallRule -DisplayName "Deneb (TCP 5000)" -Direction Inbound -Protocol TCP -LocalPort 5000 -Action Allow -Profile Private`
- Backend lokal: `dotnet run --project src/Deneb.Host` (→ http://localhost:5000), Tests: `dotnet test`
- Frontend (in `web/`, einmalig `npm ci`): `npm start` (→ http://localhost:4200, Proxy für `/api` und `/hubs` auf
  Port 5000, Backend muss laufen), `npm test` (alle fünf Projekte), `npm run build` (→ `src/Deneb.Host/wwwroot`,
  danach liefert der Host die App unter http://localhost:5000 aus)
- Bis das Angular-Build in `wwwroot` liegt, warnt der Host beim Start „WebRootPath was not found“ – erwartet.
- NuGet: Auf nuget.org ist bereits .NET 11 aktuell. `Microsoft.AspNetCore.*`-/`Microsoft.Extensions.*`-Pakete
  daher mit Version `10.0.x` hinzufügen (`dotnet add package … --version 10.0.14`), sonst NU1202.

---

## 8. Offene Punkte

- [ ] Toyota: Anmeldung mit echten Zugangsdaten im Dauerbetrieb beobachten (Token-Laufzeit, Erneuerung, ob Toyota
      zusätzliche Schritte wie einen Bestätigungscode verlangt – dann meldet die Sitzung „nicht abgeschlossen“)
- [ ] Bedeutung von Service-Kategorie `VDE` klären
- [ ] Kartendarstellung: Offline-Kachel / OSM-Tiles / statisches Bild? (Mockup zeigt stilisierte Karte; umgesetzt ist
      vorerst genau diese schematische Karte mit Pin in der Mitte, Koordinaten darunter)
- [ ] Astro-Plugin: Datenquelle festlegen (N.I.N.A. Advanced API oder StarMessenger-Endpunkt), Detailansicht = bestehendes StarMessenger-Design auf 1920 × 1200 anpassen
- [ ] Verlauf: dritter Tab „Ladestand" mit Kurve aus SQLite-Snapshots (Daten werden schon aufgezeichnet,
      `ITelemetrySnapshotStore.GetSinceAsync`; fehlt: Endpunkt + UI)
- [ ] Benachrichtigungen in SQLite zwischenspeichern, falls die API nur einen begrenzten Zeitraum liefert (noch nicht geprüft)
- [ ] Weitere `chargingStatus`-Werte außer `"none"` kennenlernen (angenommen: `"charging"`; Unbekanntes → `Unknown`)
- [ ] Nachtmodus automatisch nach Uhrzeit / Dämmerung?
- [ ] Einstellungen mit Inhalt füllen (Plugins ein/aus, Polling-Intervall, Nachtmodus-Zeiten, Laufleistung `Auto:Mileage`).
      Ansicht und Button stehen (5.4); fehlt: Endpunkte zum Lesen/Speichern im Host und je Plugin eine `settings`-Komponente
- [ ] PV: Verhalten von `wr2` nachts prüfen (Datamanager-Karte im Nachtmodus nicht erreichbar? Dann zeigt die Detailansicht
      „nicht erreichbar" – ggf. nachts als „schläft" statt als Fehler darstellen)
- [ ] PV: Lücken im Tagesverlauf (Dienst aus, Neustart) aus `GetArchiveData.cgi` der Datamanager nachfüllen
- [ ] PV: Hausverbrauch-Formel einmal mit Solar.web vergleichen (Annahme: `wr2` speist hinter dem Smart Meter ein)
- [ ] PV: weitere `Battery_Mode`-Werte und Wechselrichter-Statuscodes im Betrieb kennenlernen; Akku-Ladestand als eigene Kurve?

## 9. Nächste Schritte (für Claude Code)

1. ~~Solution + Projekte gemäß Struktur anlegen, `IDashboardPlugin` + Registry + SignalR-Hub~~ – erledigt 15.12.2026
   (Git-Repo, `.gitignore`, Polling im Host, REST + SignalR, 29 Tests grün)
2. ~~`ToyotaApiClient` mit typisierten DTOs, `FakeToyotaApiClient`, anonymisierte Fixtures~~ – erledigt 15.12.2026
   (43 Tests; `ToyotaFixturesTests` schlägt an, sobald eine gültige VIN oder echte Koordinaten in den Fixtures landen)
3. ~~`AutoPlugin.RefreshAsync` + SQLite-Snapshot-Logging~~ – erledigt 15.12.2026
   (Teilausfälle, Kachel/Detail-Modelle, Übersetzungen, Verlauf; 113 Tests gesamt; Beispiel-JSON in `docs/api/`)
4. ~~Angular-Workspace: Shell, Startbildschirm, Auto-Kachel + Auto-Detail~~ – erledigt 15.12.2026
   (Core-Library, Astro-Gerüst, Hub-Meldung `PluginRefreshFailed`; 41 Frontend-Tests mit den Beispiel-JSONs aus `docs/api/`;
   im Browser bei 1920 × 1200 gegen die Mockups geprüft, inkl. Nachtmodus, Refresh und Wiederverbindung)
5. ~~PV-Plugin für beide Fronius-Wechselrichter~~ – erledigt 17.12.2026
   (Backend mit Teilausfällen und 5-Minuten-Verlauf, 74 Tests; Angular-Library mit Kachel, Detail und Tageskurve, 19 Tests;
   im Browser bei 1920 × 1200 geprüft, inkl. Nachtmodus)
   - ~~Auto: Laufleistung je Vertragsjahr und -monat mit Balken~~ – erledigt 17.12.2026 (Konfiguration `Auto:Mileage`;
     Kachel und Detail teilen sich `dn-auto-mileage-period`)
6. Kiosk-/systemd-Dateien unter `deploy/`
