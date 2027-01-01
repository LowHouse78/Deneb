# Deneb – Raspberry-Pi-Dashboard

Projektübersicht für Claude Code. Projektordner: `C:\Projects\Deneb`

Stand: 01.01.2027 · Sprache der UI: Deutsch · Entwickler-Background: C# / Angular

Ein Raspberry Pi zeigt auf einem 10,1″-Touchdisplay (1920 × 1200) einen Kachel-Startbildschirm.
Jede Kachel ist ein **Plugin** mit eigener Detailansicht. Plugins: **Auto** (Toyota C-HR+, vollelektrisch),
**Photovoltaik** (zwei Fronius-Wechselrichter, Akku), **Kalender** (Google Kalender u. a. per iCal-Adresse) und **Astrosession**
(StarMessenger / N.I.N.A.).
Weitere Plugins sollen später ohne Umbau des Frameworks dazukommen.

Mockups (Design-Referenz): https://claude.ai/artifact/WtuLJJ98UcoqEYonFj7MkH

## Dateien in diesem Ordner

| Pfad | Inhalt |
|---|---|
| `CLAUDE.md` | diese Übersicht (Entscheidungen, Architektur, Design, API-Mapping, nächste Schritte) |
| `docs/design/` | Screenshots, `tokens.css`, Mockup-Quelltexte, Hinweise zur Umsetzung → `docs/design/README.md` |
| `docs/api/` | Beispiel-JSON von `/api/plugins` und Kachel/Detail aller Plugins (anonymisiert bzw. Demo-Daten) → `docs/api/README.md` |
| `docs/api/starmessenger-ingest.md` | Vertrag für den Empfang von StarMessenger, gilt auch für das Plugin und später StarBoard |
| `web/` | Angular-Workspace (Shell, Core, Plugin-Libraries) → `web/README.md` |
| `samples/toyota/` | echte API-Antworten als JSON, je Endpunkt eine Datei → `samples/toyota/README.md` |
| `samples/fronius/` | echte Antworten der Fronius Solar API beider Datamanager → `samples/fronius/README.md` |
| `Deneb.slnx` | Solution (alle Projekte unter `src/` und `tests/`, dazu `web/Deneb.Web.esproj` für Visual Studio) |
| `src/` | Backend: Host, Plugin-Abstraktionen, Plugins (siehe Abschnitt 3) |
| `tests/Deneb.Host.Tests/` | xUnit: Registry, REST-API, Polling, SignalR (Host läuft im Speicher) |
| `tests/Deneb.Plugins.Auto.Tests/` | xUnit: Toyota-DTOs, HTTP- und Fake-Client, DI; `Fixtures/toyota/` = **anonymisierte** API-Antworten |
| `tests/Deneb.Plugins.Pv.Tests/` | xUnit: Fronius-Client, Wattpilot (Anmeldung, Verbindung gegen simulierte Wallbox), Berechnungen, Verlauf, DI; `Fixtures/fronius/` = **anonymisierte** Antworten, `Fixtures/wattpilot/` = erfundene Nachrichten |
| `tests/Deneb.Plugins.Astro.Tests/` | xUnit: Demo-Quelle, Empfang (Speicherung, Quelle), Kachel-/Detaildaten, DI |
| `tests/Deneb.Plugins.Calendar.Tests/` | xUnit: iCal lesen (Serien, Ausnahmen, Zeitzonen), Abruf und Ausfälle, Kachel-/Monatsdaten, Demo-Quelle, DI; alle Kalender erfunden |
| `deploy/` | Raspberry Pi: systemd-Dienst, `install.sh`, `publish.ps1` → `deploy/README.md` |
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
   bekommt dieselbe Oberfläche, auf die Fenstergröße skaliert (Handys: Punkt 23). Keine Anmeldung → nur im Heimnetz, von unterwegs per VPN,
   nie per Portfreigabe im Router.
10. **Laufleistung** (17.12.2026): Kontingent 15.000 km je Vertragsjahr ab 01.12.2026, je Monat ein Zwölftel, ab 80 % rot
    (konfigurierbar unter `Auto:Mileage`, Einstellungen-UI folgt). Auf der Auto-Kachel ist das die wichtigste Information:
    Die 6 Statusfelder wurden dafür entfernt.
11. **Zugangsdaten in den Einstellungen** (18.12.2026): Toyota-Konto (Benutzername, Passwort, API-Schlüssel) und die
    Adressen der Fronius-Datamanager lassen sich in der Oberfläche erfassen, verdeckt eingegeben. Gespeichert wird
    verschlüsselt im Host (Data Protection). Auf dem Pi: eigenes Dienstkonto und ein per systemd-creds an das Gerät
    gebundener Schlüsselbund (Abschnitt 7a, `deploy/`).
12. **Astro-Plugin: erst die Oberfläche** (18.12.2026): Datenquelle bleibt offen, bis dahin Demo-Daten (`Astro:Mode`).
    Vorlage ist StarBoard (Web-Dashboard zu StarMessenger): Detailansicht = dessen Hauptbereich, Einstellungen = dessen
    linke Seitenleiste. Kachel: aktueller RMS mit kleinem Guiding-Verlauf und Ausreißern, dazu der HFR.
13. **Anzeige-Einstellungen im Host** (18.12.2026): Die Astro-Einstellungen gelten auf allen Geräten (am PC einstellen,
    am Kiosk wirksam). Gespeichert unverschlüsselt im Host (`preferences.json`, Abschnitt 7b), Änderungen kommen per SignalR.
    Nur der Zeitraum der Detailansicht (1 h / 3 h / Ganze Nacht) bleibt je Gerät im Browser – er ist Ansicht, keine Einstellung.
14. **Auto laden in der PV-Ansicht** (23.12.2026): Geladen wird an einer **Fronius Wattpilot**-Wallbox. Weder die Solar API
    der Datamanager noch die Toyota-API liefern die Ladeleistung → das PV-Plugin liest den Wattpilot über dessen lokale
    WebSocket-Schnittstelle (inoffiziell, wie die Wattpilot-App; nur lesen, nie steuern). Wie in Solar.web ist das Auto ein
    eigener Verbraucher: „Hausverbrauch“ ohne Auto, Autarkie weiter aus dem Gesamtverbrauch. Adresse und Passwort der
    Wallbox in den PV-Einstellungen (verschlüsselt); ohne Wallbox bleibt alles wie bisher. Toyota liefert beim Laden
    zusätzlich die Restladezeit → „Voll voraussichtlich …“ in der Auto-Detailansicht.
15. **Astrosessions blättern** (23.12.2026): Die Detailansicht zeigt immer genau eine Session, ‹ › wechselt. Grenze ist nicht
    das Datum: Eine neue Session beginnt nach **mehr als 4 Stunden** ohne Bild oder bei einem **neuen Ziel**; kürzere Pausen
    (Technik, Wolken) gehören dazu. Verglichen wird mit der direkt vorigen Session, auch bei anderem Ziel.
16. **StarMessenger sendet an den Raspi** (24.12.2026): Das N.I.N.A.-Plugin StarMessenger bekommt die Option **„Send Data to
    StarBoard“** und schickt jedes gespeicherte Bild per REST an Deneb (Push, weil der N.I.N.A.-PC tagsüber aus ist; mit
    Zwischenspeicher im Plugin und eigenem Schlüssel). **StarBoard** ist ein eigenes, für Windows gedachtes Projekt, das
    später für die Astro-Community veröffentlicht wird; Denebs Astro-Dashboard bleibt privat. Reihenfolge: Deneb, dann das
    Plugin, dann StarBoard nach derselben Schnittstelle (`docs/api/starmessenger-ingest.md`, ohne Deneb-Bezug).
17. **Vergangene Tage in der PV-Ansicht** (25.12.2026): Der Tagesverlauf lässt sich mit ‹ › tageweise zurückblättern. Die
    Solar.web-API kann das auch, bleibt aber kostenpflichtig (Punkt 8) → fehlende Tage kommen aus dem **Archiv der
    Datamanager** (`GetArchiveData.cgi`), einmal geholt und dann in SQLite. Damit schließen sich auch Lücken von heute.
18. **Übersicht mit Seiten, Kalender-Plugin** (25.12.2026): Die Übersicht wird **gewischt**; Astro liegt auf Seite 2, der
    Kalender auf Seite 1. Gewischt wird nur in der Übersicht, nicht zwischen Detailansichten. Die Seite bleibt stehen, kein
    Rücksprung nach Zeit. Kalender: erst das **Layout mit Demo-Terminen**, dann die Quelle (Google Kalender). Kachel =
    nächster Termin + drei folgende, Detail = Monat + Tagesliste.
19. **Kalenderquelle: geheime iCal-Adresse** (25.12.2026): je Kalender eine Adresse, in den Einstellungen erfasst und
    verschlüsselt gespeichert. Kein Google-Projekt und kein OAuth nötig, geht auch mit anderen Anbietern; dafür nur lesend.
20. **Das Auto selbst fragen** (26.12.2026): Nach dem Einstecken zeigte Deneb fast eine halbe Stunde „Lädt nicht“, weil die
    Toyota-Cloud nur die letzte Meldung des Autos kennt. Der Aktualisieren-Knopf fragt jetzt das Auto selbst (Antwort beim
    Laden nach rund 20 s), automatisch nur, wenn es lädt, ohne sich zu melden – jede Abfrage kostet 12-V-Batterie.
    „Lädt“ ist im Auto-Plugin grün, Chip und Balken.
21. **„davon Fahrzeug laden“** (26.12.2026): In der PV-Detailansicht zeigt die Karte „Hausverbrauch“ den Gesamtverbrauch mit Auto,
    darunter die aktuelle Ladeleistung laut Wallbox (ändert Punkt 14). Kachel und Tagesverlauf bleiben: Haus ohne Auto, Auto extra.
22. **Kalender: Woche statt Monat** (26.12.2026): Die Detailansicht öffnet mit der Woche; ein Knopf zwischen den Pfeilen schaltet
    zwischen Woche und Monat um (ändert Punkt 18). Die Wahl wird nicht gespeichert, die Tagesliste rechts bleibt in beiden.
23. **Eigenes Layout für Handys** (26.12.2026): Auf dem Handy war die verkleinerte Fläche unlesbar. Auf schmalen Fenstern gilt
    jetzt ein **kompaktes Layout**: lesbare Schrift, Karten untereinander, die Seite scrollt (Abschnitt 5.7, ändert Punkt 9).
    Dieselben Komponenten, nur andere Styles; am Kiosk-Display ändert sich nichts.
24. **Abdunkeln bei Inaktivität, Rubrik „Allgemein“** (01.01.2027): Nach 5 min ohne Berührung (einstellbar) geht das Display am Pi
    auf Helligkeit **3** – am echten Display ausprobiert: der kleinste sichtbare Wert, 2 und 1 sind schwarz. Die erste Berührung macht nur
    wieder hell. Die Einstellungen haben dafür eine plugin-unabhängige Rubrik „Allgemein“, die später weiter wächst.
25. **Diashow statt Abdunkeln** (01.01.2027): In „Allgemein“ zuschaltbar. Entweder – oder: Mit Diashow zeigt der Pi bei Inaktivität
    Bilder in voller Helligkeit und dunkelt nie ab, ohne gilt Punkt 24. Bilder ganz sichtbar im eigenen Seitenverhältnis, Rest schwarz,
    zufällige Reihenfolge, Wechselzeit einstellbar. Fester Ordner `/srv/deneb/bilder`, weil der Dienst nicht in `/home` schauen darf.
26. **Herunterfahren per Knopf** (01.01.2027): In „Allgemein“, mit Rückfrage, damit der Pi sauber ausgeht, bevor der Strom getrennt wird.
    Nur am Gerät selbst: Ohne Anmeldung könnte ihn sonst jeder im Heimnetz ausschalten.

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
   ├─ PV-Plugin     → Fronius Solar API v1 beider Datamanager im Heimnetz (alle 15 s), Wallbox (Wattpilot) per WebSocket
   ├─ Kalender-Plugin → iCal-Adressen (Google Kalender u. a.), alle 5 min
   ├─ Astro-Plugin  ← StarMessenger (N.I.N.A.-PC) sendet per REST an /api/starmessenger/v1
   └─ SQLite        → Verlauf (Auto: Telemetrie-Snapshots; PV: 5-Minuten-Mittel; Astro: Bilder und StarMessages)
```

### Grundsätze
- **Zugangsdaten / Tokens nur im Backend.** Erfasst werden sie in den Einstellungen (oder per user-secrets /
  Umgebungsvariablen); der Browser schickt sie einmal an den Host und bekommt sie nie zurück – Geheimnisse gar nicht,
  Kennungen nur gekürzt („ma•••@example.com“). Speicherung siehe Abschnitt 7a. Tokens verlassen den Host nie.
- **Keine Anmeldung in der App**: Wer den Host erreicht, sieht alle Daten (auch den Standort des Autos) und kann einen
  Refresh auslösen. Daher nur im Heimnetz erreichbar machen; von unterwegs per VPN (WireGuard, Tailscale).
- Mehrere Browser gleichzeitig sind kein Problem: Abgerufen wird nur im Host, alle Clients bekommen denselben Stand per SignalR.
- Toyota-Endpunkte sind (soweit bekannt) **keine offiziell dokumentierte öffentliche API** → Zugriff in **einer** Client-Klasse kapseln (`ToyotaApiClient`), damit Änderungen nur eine Stelle betreffen.
- **Polling-Intervall 10–15 min.** Das Fahrzeug meldet nur, wenn es aktiv ist (Beispiel: Daten von gestern 18:18), beim Laden etwa alle 16 min. Häufigeres Pollen bringt nichts; aktueller wird es nur, wenn man das Fahrzeug selbst fragt (Abschnitt 6, „Abfrage beim Fahrzeug“).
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
  `Program.cs` = Reihenfolge der Kacheln; was nicht mehr ins Raster passt, kommt auf die nächste Seite. Doppelte oder ungültige Ids lassen den Start scheitern.
- REST (JSON in camelCase, Enums als String, Zeiten UTC):

| Methode | Pfad | Antwort |
|---|---|---|
| GET | `/api/plugins` | Liste: `id`, `name`, `tileSize`, `pollIntervalSeconds`, `lastRefresh`, `lastAttempt`, `lastError` |
| GET | `/api/plugins/{id}` | ein Eintrag wie oben, sonst 404 |
| GET | `/api/plugins/{id}/tile` | Kacheldaten (200) · 204 solange keine Daten · 404 unbekannt |
| GET | `/api/plugins/{id}/detail` | Detaildaten, Statuscodes wie bei `tile` |
| GET | `/api/plugins/{id}/detail/{key}` | ein Eintrag der Detailansicht (Astro: eine Session, PV: ein Tag `2026-12-23`, Kalender: ein Monat `2026-12`); 404 ohne `IPluginDetailItems` oder ohne diesen Eintrag |
| POST | `/api/plugins/{id}/refresh` | 202, Refresh angestoßen (Refresh-Button); Ergebnis kommt per SignalR. Plugins mit `IPluginUserRefresh` erfahren, dass der Nutzer aktualisiert hat (Auto: fragt das Fahrzeug, bis zu 1 min) |
| GET | `/api/plugins/{id}/credentials` | Felder der Zugangsdaten (`key`, `label`, `kind`, `group`, `source`, `display`) – ohne Geheimnisse; `[]` ohne `IPluginCredentials` |
| PUT | `/api/plugins/{id}/credentials` | `{ values: { "<key>": "<wert>" } }`, nur JSON; `""` entfernt einen gespeicherten Wert. 200 + neuer Stand, 400 je Feld, 404; stößt einen Refresh an |
| POST | `/api/plugins/{id}/credentials/generate` | `{ key }`, nur JSON; erzeugt einen Schlüssel (Feld `Generated`), Antwort einmalig mit `value` |
| GET | `/api/plugins/{id}/preferences` | Anzeige-Einstellungen des Plugins (JSON-Objekt, Inhalt bestimmt das Frontend) · 204 solange nichts gespeichert · 404 unbekannt |
| PUT | `/api/plugins/{id}/preferences` | ersetzt sie; nur JSON-Objekte (sonst 400), höchstens 16 KiB (sonst 413), 404 unbekannt. 200 + gespeicherter Stand, meldet `PluginPreferencesChanged` |

- `lastRefresh` = „Abgerufen HH:MM“ (Abrufzeit). Fahrzeug-Zeitstempel liefert das Plugin in seinen Daten.
- Unabhängig von Plugins: `GET/PUT /api/preferences` = allgemeine Einstellungen (Regeln wie `…/{id}/preferences`, Hub-Meldung mit
  der Id `$general`); `GET /api/display` → `{ available }`, `PUT /api/display` `{ level }` (`Normal`, `Dimmed`, `Full`) stellt sie ein, nur vom
  Gerät selbst (sonst 403); `GET /api/power` → `{ enabled, local }`, `POST /api/power/off` `{ confirm: true }` fährt es herunter (Abschnitt 7).
- SignalR-Hub `/hubs/dashboard` sendet `PluginUpdated(pluginId)` nach jedem **erfolgreichen** Refresh
  (Frontend lädt `/api/plugins/{id}` und `tile` bzw. `detail` neu) und `PluginRefreshFailed(pluginId)` nach einem
  fehlgeschlagenen (Frontend lädt nur `/api/plugins/{id}` → `lastError`; beendet die Refresh-Anzeige), dazu
  `PluginPreferencesChanged(pluginId)` nach dem Speichern von Anzeige-Einstellungen (alle Geräte laden sie neu).
- Empfängt ein Plugin Daten von außen, bringt es eigene Endpunkte mit (`app.MapStarMessengerApi()` in `Program.cs`) und stößt
  danach über `IPluginRefresher` einen Refresh an.
- `index.html` kommt mit `Cache-Control: no-cache`, damit alle Geräte nach einem Update die neue Oberfläche laden.
- Unbekannte `/api/…`-Pfade liefern 404; alle anderen Pfade fallen auf `wwwroot/index.html` (Angular-Routing).

**Frontend** (umgesetzt, `web/`, Angular 21, zoneless, Signals, Vitest):
- `projects/shell`: App-Shell, Router `/` (Startbildschirm, Kachel-Grid 4 × 2), `/plugin/:id` (Detailansicht) und
  `/settings` bzw. `/settings/:id` (Einstellungen, siehe 5.4).
  Die Oberfläche ist eine Bühne von 1920 × 1200 px (auf Handys schmaler, Abschnitt 5.7); `stage.ts` skaliert sie per `transform` (kompakt per `zoom`) ins Browserfenster
  (ganz sichtbar, Seitenverhältnis bleibt, Rand in `--bg`). Auf dem Kiosk-Display ist der Faktor genau 1.
  Kacheln stehen in einem Link auf die Detailansicht.
  **Seiten** (`home/pages.ts`): `layoutPages` verteilt die Kacheln in Backend-Reihenfolge; passt eine nicht mehr, beginnt
  eine neue Seite. Die gewählte Seite hält `HomePager` im Speicher (bleibt nach der Detailansicht, nach dem Neuladen Seite 1).
  **Wischen** (`home/swipe.ts`) bewusst mit Zeigerereignissen, nicht mit Scroll-Snap: Raspberry Pi OS gibt Touch als Maus
  weiter. Ab 16 px ist es kein Antippen mehr, ab 320 px oder mit Schwung wechselt die Seite; der Klick danach wird verschluckt.
  **Ruhezustand** (`display/idle-display.ts`, nur `KioskMode`): abdunkeln oder Diashow. Zählt Berührungen, Tasten und Mausrad, bewusst
  nicht `pointermove` (Chromium meldet es auch ohne Bewegung). Solange er gilt, liegt eine unsichtbare Abdeckung über allem. Nach dem
  Wiederverbinden schickt es den Zustand erneut, weil der Host immer hell beginnt.
  **Diashow** (`display/slideshow.ts`, Reihenfolge in `slideshow-queue.ts`): zwei Bilder übereinander, das verdeckte lädt das nächste vor.
  Unlesbare Bilder überspringt sie; vor jeder Runde fragt sie die Liste neu ab. Ohne Bilder startet sie nicht.
- `projects/core` (`@deneb/core`): `DashboardStore` (Plugin-Liste, Kachel-/Detaildaten, Reload bei Hub-Meldungen,
  ältere Antworten überschreiben keine neueren), `DashboardHub` (SignalR, verbindet sich nach Abbruch selbst wieder
  und lädt dann alles neu), `DashboardApi`, `PluginPreferences` (Anzeige-Einstellungen je Plugin im Host: `watch` lädt einmal,
  `value` als Signal, `save` übernimmt sofort und schreibt nach 400 ms; lädt bei Hub-Meldung neu, außer eine eigene Änderung
  ist noch nicht gespeichert; fehlgeschlagenes Speichern wiederholt es nach der Wiederverbindung),
  `ThemeService` (Nachtmodus, in `localStorage`), `KioskMode` (`/?kiosk`: kein Mauszeiger, kein
  Kontextmenü; bleibt im Profil, `?kiosk=0` schaltet ab), `Clock`, Formate
  (`format.ts`, immer Europe/Berlin), Rechnen mit Kalendertagen (`day-key.ts`) und UI-Grundelemente (`dn-icon`, `dn-chip`, `dn-tile-header`, `dn-detail-header`,
  `dn-progress-bar`, `dn-night-toggle`). Globale Styles + Tokens: `projects/core/src/styles/deneb.css`.
- Pro Plugin eine **Angular-Library** (`@deneb/plugin-auto`, `@deneb/plugin-pv`, `@deneb/plugin-calendar`, `@deneb/plugin-astro`) mit Kachel- und
  Detail-Komponente, beide mit den Inputs `info` (PluginInfo) und `data` (Daten oder `null`), dazu optional `icon` und eine
  Einstellungen-Komponente `settings` (nur Input `info`) für die Einstellungen-Ansicht. Registrierung in
  `projects/shell/src/app/app.config.ts` über `provideDashboardPlugins(AUTO_PLUGIN, PV_PLUGIN, CALENDAR_PLUGIN, ASTRO_PLUGIN)`.
  Neue Plugins = Rebuild (bewusst einfacher als Module Federation). Ohne registrierte Oberfläche zeigt die Shell eine Ersatzkachel.
- Libraries werden **aus dem Quelltext** in die Shell kompiliert (tsconfig-Pfade auf `src/public-api.ts`, kein ng-packagr).
- Header: Uhr, Datum, „N Plugins aktiv“, Seitenpunkte, Verbindungs-Chip (`navigator.onLine` + Hub-Status: „WLAN“ / „Dienst getrennt“ /
  „Offline“), Nachtmodus, Einstellungen (Zahnrad, führt auf `/settings`).

### Struktur
```
Deneb/
├─ CLAUDE.md
├─ Deneb.slnx, global.json, Directory.Build.props
├─ src/
│  ├─ Deneb.Host/                  # ASP.NET Core: Program.cs, Plugins/ (Registry, Polling, Endpunkte), Settings/ (Zugangsdaten verschlüsselt, Anzeige-Einstellungen), Display/ (Helligkeit, Diashow), Power/ (Herunterfahren), Hubs/, wwwroot (nicht versioniert)
│  ├─ Deneb.Plugins.Abstractions/  # IDashboardPlugin, TileSize, AddDashboardPlugin<T>()
│  ├─ Deneb.Plugins.Auto/          # AutoPlugin, Toyota/ (Client, DTOs), Mapping/, Model/ (Kachel/Detail), History/ (SQLite)
│  ├─ Deneb.Plugins.Pv/            # PvPlugin, Fronius/ (Client, DTOs), Mapping/, Model/, History/ (5-Minuten-Mittel, SQLite)
│  ├─ Deneb.Plugins.Calendar/      # CalendarPlugin, Source/ (ICalendarSource), Feeds/ (iCal), Demo/, Mapping/, Model/
│  └─ Deneb.Plugins.Astro/         # AstroPlugin, Source/ (IAstroSource), Demo/ (Demo-Nächte), Mapping/, Model/
├─ tests/
│  ├─ Deneb.Host.Tests/            # xUnit + WebApplicationFactory + SignalR-Client
│  ├─ Deneb.Plugins.Auto.Tests/    # xUnit, Fixtures/toyota/ (anonymisiert)
│  ├─ Deneb.Plugins.Pv.Tests/      # xUnit, Fixtures/fronius/ (anonymisiert)
│  ├─ Deneb.Plugins.Calendar.Tests/ # xUnit, erfundene iCal-Kalender, Demo-Quelle mit fester Uhr
│  └─ Deneb.Plugins.Astro.Tests/   # xUnit, Demo-Quelle mit fester Uhr
├─ web/                            # Angular-Workspace (npm), Build-Ausgabe → src/Deneb.Host/wwwroot
│  ├─ Deneb.Web.esproj             # macht web/ in Visual Studio sichtbar; dotnet build/test ruft kein npm auf
│  ├─ projects/shell/              # App, Startbildschirm, Detail-Route, Einstellungen, Proxy-Konfiguration
│  ├─ projects/core/               # @deneb/core: Store, Hub, API, Formate, UI-Bausteine, styles/deneb.css
│  ├─ projects/plugin-auto/        # @deneb/plugin-auto: Kachel + Detail (Karten in lib/detail/)
│  ├─ projects/plugin-pv/          # @deneb/plugin-pv: Kachel + Detail (Karten und Tageskurve in lib/detail/)
│  ├─ projects/plugin-calendar/    # @deneb/plugin-calendar: Kachel + Detail (Woche, Monat und Tagesliste in lib/detail/)
│  └─ projects/plugin-astro/       # @deneb/plugin-astro: Kachel, Detail (Karten und Diagramme in lib/detail/, lib/chart/), Einstellungen
└─ deploy/                         # Pi: deneb.service, install.sh, publish.ps1, deneb.env.example, kiosk-install.sh, deneb-kiosk.sh
```

Plugin-Bibliotheken referenzieren das ASP.NET-Core-Shared-Framework (`<FrameworkReference Include="Microsoft.AspNetCore.App" />`)
statt einzelner `Microsoft.Extensions.*`-Pakete; sie laufen nur im Host.

---

## 4. Design-System (verbindlich)

### Grundregeln für das Display
- Mindestschrift **22 px** (224 ppi, Lesedistanz 0,5–2 m)
- Touch-Flächen **≥ 88 px** (≈ 1 cm)
- Feste Fläche **1920 × 1200**, kein Scrollen der Seite; nur definierte Bereiche scrollen (Verlauf).
  Größere Bildschirme zeigen dieselbe Fläche skaliert; Maße daher immer für 1920 × 1200 planen und danach das kompakte
  Layout (5.7) ergänzen. Jede neue Karte braucht beides.
  Zeigerpositionen immer mit `pointerFraction` (`@deneb/core`) rechnen, nie mit festen Pixeln (wegen der Skalierung).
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
| `--c3` (Astro: RMS Total, Himmelsqualität; PV: Auto im Tagesverlauf) | `#E7ECF4` | `#FFB0A6` |
| `--band` (Astro: Bortle-Bänder) | `rgba(160,190,255,.05)` | `rgba(255,90,70,.06)` |
| `--fL` `--fR` `--fG` `--fB` `--fHa` `--fO3` `--fS2` (Astro: Filter) | `#D8DEE9` `#F07167` `#5FD39A` `#6CB4FF` `#C77DFF` `#4FD1C5` `#E9C46A` | `#FFB0A6` `#FF7466` `#D45A4C` `#B23A2F` `#7E2219` `#E0584A` `#FFC4BB` |
| `--k1` … `--k6` (Kalender, in der Reihenfolge der Quelle, danach von vorn) | `#6CB4FF` `#5FD39A` `#F6A04D` `#C77DFF` `#E9C46A` `#F28BB2` | `#FF7466` `#FFC4BB` `#B23A2F` `#D45A4C` `#FFB0A6` `#7E2219` |

### Maße & Komponenten
- Seiten-Padding: Start 48/64 px, Detail 40/56 px; Kartenradius **28 px**, innere Felder 18 px
- Header 96 px: Uhrzeit 88 px (Space Grotesk), Datum 30 px, Icon-Buttons 88 × 88, Radius 22
- Chips: Höhe 48–56 px, Radius = halbe Höhe, Punkt + Text
- Große Werte: 190–200 px (Ladestand, Reichweite), Einheit 56–72 px in `--muted`
- Alle Tokens als CSS: Referenz `docs/design/tokens.css`, im Code gilt `web/projects/core/src/styles/deneb.css` (bei Änderungen beide anpassen)
- Fortschrittsbalken: Höhe 40 px, Radius 20, Füllung `--ok` (Auto auch beim Laden; PV-Akku beim Laden `--c2`)
- Warnbanner: Rahmen `--warn`, Hintergrund `--panel2`, Icon + Titel 26 px + Untertitel 22 px
- Segment-Tabs: Höhe 72 px, aktiv = `--text`-Hintergrund mit `--bg`-Schrift

---

## 5. Screens

### 5.1 Startbildschirm (Kachelauswahl)
- Header: Uhrzeit, Datum, „N Plugins aktiv", Seitenpunkte (nur bei mehreren Seiten, je 88 px), WLAN-Chip, Nachtmodus,
  Einstellungen
- **Seiten** zum Wischen (auch Punkte antippen oder Pfeiltasten): Seite 1 = Auto, PV, Kalender; Seite 2 = Astro. Am Rand
  federt der Inhalt nur
- Je Seite ein Grid **4 Spalten × 2 Zeilen**, Gap 32 px
  - **Auto 2×2**: Name, „Abgerufen HH:MM · Fahrzeug: <Zeit>", Chip Ladestatus, Ladestand groß,
    Restreichweite (mit Klima), Balken, „ohne: X km", darunter **Laufleistung**: Jahr | Monat nebeneinander
    (Prozent 72 px, Balken, „491 von 15.000 km“, „noch 14.509 km“; ab 80 % rot), „Details ›".
    Ohne `Auto:Mileage:StartDate` bleibt der untere Teil leer. Die früheren 6 Statusfelder (Verriegelt · Klima ·
    Hinweise · Geparkt seit · Kilometerstand · Meldungen) sind entfallen – sie stehen in der Detailansicht.
  - **PV 2×1**: „Abgerufen HH:MM · heute X kWh", Chip Netz (Speist ein / Netzbezug / Ausgeglichen),
    PV-Leistung groß, daneben Hausverbrauch (ohne Auto), Auto, Netz, Akku. Die Auto-Zeile gibt es nur, solange ein Auto an
    der Wallbox steckt: „3,68 kW Auto lädt“, sonst „8,42 kWh Auto angesteckt“ / „Auto geladen“ (seit dem Anstecken)
  - **Kalender 2×1**: „Abgerufen HH:MM · heute noch N Termine“, Chip = Kalender des nächsten Termins mit Farbe; links der
    **nächste Termin** („in 45 min“ / „Jetzt“ / „Morgen“, Uhrzeit 84 px, Titel, „bis 15:00 · Ort“), rechts die **drei
    folgenden**, auch über Mitternacht hinaus (Tag als Überschrift, außer heute). Heute noch offene Termine mit Uhrzeit gehen
    vor ganztägigen. Ausgefallene Kalender stehen statt der Anzahl in `--warn` („Familie nicht abrufbar“)
  - **Astro 2×1**: „Abgerufen HH:MM · <Ziel> · Bild #n“ (beendet: „16./17.12. · <Ziel>“), Chip Läuft / Beendet /
    Keine Session / Nicht verbunden; links **RMS Total** groß (68 px, RA/Dec darunter) und **HFR** (44 px, „+0,03 ggü. Median“),
    rechts der **Guiding-Verlauf** der ganzen Session (Total kräftig in `--c3`, RA `--c1`, Dec `--c2`, Grenze gestrichelt),
    **Ausreißer** = Bilder mit RMS Total über der Grenze als Punkte in `--warn`, Legende „5 Ausreißer über 1,00″“.
    Ohne Grenze (Einstellungen „Aus“): Median + 3 × 1,4826 × MAD. Werte über der Grenze färben RMS bzw. HFR `--warn`.
  - **Platzhalter 2×1** (gestrichelt): „Plugin hinzufügen" – nur auf der letzten Seite und nur, wenn 2×1 dort noch passt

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
- Header: Zurück, Titel, „2 Anlagen · Messwerte von <Zeit>", nicht erreichbare Anlagen bzw. „Wallbox nicht verbunden“ in
  `--warn`, Abgerufen, Refresh, Nachtmodus
- **Zeile 1 (400 px), vier Karten**: Erzeugung (je Anlage, heute) | Hausverbrauch (**mit** Auto; „davon Fahrzeug
  laden“ = Ladeleistung der Wallbox, „–“ ohne Wallbox oder Verbindung; Autarkie, Eigenverbrauch jetzt) | Netz (Bezug/Einspeisung heute) | Akku (Ladestand, Balken, Leistung – Richtung im Chip –,
  Kapazität, Zelltemperatur oder abweichende Betriebsart).
  **Mit Wallbox fünf Karten**, „Auto“ nach dem Hausverbrauch: Chip (Lädt / Angesteckt / Geladen / Kein Auto / Fehler /
  Getrennt), Ladeleistung, Seit Anstecken, Heute geladen, Ladestrom („3 × 16 A“, nur beim Laden), Modus; getrennt: Grund und
  „Zuletzt“. Die fünf Karten sind schmaler (Wert 96 px, Einheit 42 px, Innenabstand 28/20 px, Zeilenwerte 22 px), nur
  „Hausverbrauch“ ist mit 376 px breiter – so passt die längste Zeile „davon Fahrzeug laden 10,5 kW“ mit wenigen Pixeln Luft.
- **Zeile 2**: **Tagesverlauf** (0–24 Uhr, Erzeugung als Fläche in `--c2`, Hausverbrauch als Linie in `--c1`, Auto als Linie
  in `--c3` – nur wenn heute Wallbox-Werte aufgezeichnet wurden; Tagessummen darüber, mit Auto zusätzlich „davon Auto“;
  Antippen zeigt die Werte eines 5-Minuten-Abschnitts) | **Anlagen** (Zustand, PV jetzt, Heute, Gesamt)
- **Blättern** (`dn-pv-day-nav`, rechts im Kopf des Tagesverlaufs): ‹ früherer / › späterer Tag (88 px, bei heute gesperrt),
  dazwischen „Heute“ / „Gestern“ / Wochentag und Datum; auf einem vergangenen Tag links davon „Heute“ für den direkten Weg
  zurück. Antippen des Datums öffnet einen **Kalender** (`dn-pv-day-calendar`, mittig über der abgedunkelten Ansicht): ‹ › Monat,
  « » Jahr, bis 20 Jahre zurück, Zukunft gesperrt; Tag antippen wählt, daneben tippen oder Escape schließt. Bewusst kein
  `<dialog>`/`<input type="date">` – beide machen die Skalierung der Bühne nicht mit.
  Nur die Karte blättert, alle anderen Karten bleiben bei jetzt. Neben dem Titel steht die Herkunft („Eigene
  Aufzeichnung“, „Archiv der Wechselrichter“, „Aufzeichnung und Archiv“) oder in `--warn` eine fehlende Anlage („ohne Hybrid“).
  Während ein Tag lädt (beim ersten Mal bis zu 20 s), bleibt der vorige abgedunkelt stehen. Schnelles Blättern lädt nur den
  letzten Tag (`PastDays`, 300 ms); nach Fehlern neuer Versuch nach 35 s.

### 5.4 Einstellungen
- Erreichbar über den Zahnrad-Button rechts im Header des Startbildschirms (nach WLAN-Chip und Nachtmodus).
- Header: Zurück „Übersicht", Titel „Einstellungen", Untertitel, Nachtmodus (kein Refresh, gehört zu keinem Plugin).
- **Links (480 px)**: „Allgemein“, dann die aktiven Plugins in Kachel-Reihenfolge, je Icon + Name, Zeile 104 px hoch; gewählt = `--text`-Hintergrund
  mit `--bg`-Schrift (wie Segment-Tabs). Antippen ersetzt die URL (`/settings/<id>`), damit „Zurück“ nicht durch alle Plugins geht.
  Ohne Id ist „Allgemein“ gewählt (`/settings/general`; „general“ daher nicht als Plugin-Id verwenden).
- **Allgemein** (`general-settings.ts`, Werte in `general-preferences.ts`): alles ohne Bezug zu einem Plugin, je Thema eine Section,
  sofort gespeichert (7b). Bisher „Display bei Inaktivität“: Schalter **Diashow**. Aus: Abdunkeln nach 1, 2, 3, 5, 10, 15, 30 oder 60 min
  oder „Aus“; Hinweis in `--warn`, wenn der Host keine Helligkeit regeln kann. An: „Diashow starten“ (1–60 min), „Bildwechsel“ (5 s bis
  1 h, Standard 30 s), dazu Ordner und Anzahl der Bilder, in `--warn`, wenn keine da sind.
  Darunter „Raspberry Pi“ (`power-off.ts`): **Herunterfahren**, zweiter Schritt „Jetzt herunterfahren“ / „Abbrechen“ (verfällt nach 10 s;
  „Abbrechen“ liegt unter dem ersten Tippen). An anderen Geräten nur der Hinweis, auf dem Entwicklungsrechner fehlt der Abschnitt.
- **Rechts**: Konfiguration des gewählten Plugins – „Status“ (Kachelgröße, Abrufintervall, letzter Abruf bzw.
  „fehlgeschlagen“ in `--warn`; aus `/api/plugins`, nur Anzeige) und „Plugin-Einstellungen“ = die Komponente aus
  `DashboardPluginUi.settings`; fehlt sie, steht dort „Für <Name> gibt es noch keine Einstellungen.“ Der Bereich scrollt.
- **Auto** („Toyota-Konto“) und **PV** („Datamanager und Wallbox im Heimnetz“; Wallbox-Adresse und -Passwort optional) nutzen `dn-credentials-form` aus `@deneb/core`: je Feld
  Bezeichnung, Herkunft („Gespeichert“ / „Aus der Konfiguration“ / „Fehlt“ in `--warn`), Eingabe 88 px, Hinweis, darunter
  „Speichern“. Passwort, API-Schlüssel **und Benutzername** werden verdeckt eingegeben (`type="password"`) und nie
  vorbelegt – leer = unverändert; der Benutzername erscheint nach dem Speichern gekürzt unter der Herkunft.
  Adressen sind sichtbar und vorbelegt. Fehler des Hosts stehen am Feld. Über das Netz (HTTP, nicht localhost) steht neben
  „Speichern“ ein Hinweis, nur im eigenen Heimnetz einzugeben. Toyota passt ohne Scrollen auf die Fläche.
- **Kalender** (`calendar-settings.ts`): Stand je Kalender („Abgerufen“ oder der Grund in `--warn`), Anleitung für Google und
  `dn-credentials-form` mit einer **Gruppe** je Kalender (iCal-Adresse verdeckt, Name sichtbar), dazu immer ein freier Platz,
  höchstens 8. „Entfernen“ an der Gruppe braucht ein zweites Tippen und löscht Adresse und Name.
- **Astro**: eigene Komponente (`astro-settings.ts`) wie die Seitenleiste von StarBoard: Datenquelle (Quelle, Session,
  Bedingungen aus StarMessenger; Adresse und Schlüssel für „Send Data to StarBoard“: „Erzeugen“ zeigt ihn einmalig, „Neu
  erzeugen“ fragt nach), Schalter „Vergleich mit voriger Session“ und „StarMessages markieren“, Kanäle
  (Pushover/ntfy/E-Mail), „Angezeigte Werte“ (9 Bereiche der Detailansicht), **Grenzlinien** RMS/HFR/Sterne mit −/+ und
  „Aus“, „Aus StarMessenger übernehmen“. Gespeichert **im Host** (`PluginPreferences`, Abschnitt 7b), gilt also auf allen
  Geräten; jede Änderung wird sofort gespeichert (kein „Speichern“-Knopf). Bis der Stand geladen ist, sind die Schalter
  gesperrt („Einstellungen werden geladen …“); scheitert das Speichern, steht oben ein Hinweis in `--warn`, und nach der
  Wiederverbindung wird nachgesendet. Weggelassen: QR-Code, Archiv-Auswahl, CSV-Export, eigener Nachtmodus.

### 5.5 Astrosession (Detail)
- Header: Zurück, Titel, „StarMessenger · 100 Bilder · 3 h 20 min Integration“
  (+ „Vergleich: M 33 vom 16./17.12.“), Abgerufen, Refresh, Nachtmodus
- **Session-Zeile** (fest): Chip Live/Archiv, Ziel (40 px), „Bild #100 um 23:30 · Filter G“; daneben das
  **Blättern** (`dn-astro-session-nav`): ‹ ältere / › neuere (88 px, am Ende gesperrt), dazwischen Datum („16./17.12.2026“)
  und „21:34 – 05:33 · 6 von 7“; rechts Segment-Tabs **1 h / 3 h / Ganze Session** (je Gerät im Browser gemerkt,
  `deneb.astro.range`). Beim Öffnen die neueste Session, der die Ansicht folgt; eine gewählte ältere bleibt bei neuen Bildern
  stehen. Ältere werden einzeln geladen, solange bleiben die Karten abgedunkelt stehen.
- Darunter **scrollt** der Bereich (alles zusammen ist höher als die Fläche): 6 Kennzahlen (HFR, RMS Total, Sterne,
  Himmelsqualität, Temperatur, Integration; mit Mini-Verlauf, Status, Abweichung zum Median, auslösender StarMessage) |
  Guiding (volle Breite, 300 px, Nummern der StarMessages, Punkte wo Bedingungen erfüllt waren) | Aktuelle StarMessage
  (Vorschau + alle 21 Werte des letzten Bildes) | Bildqualität · Fokus & Temperatur | Himmelsqualität (Bortle-Bänder) ·
  Filter & Integration | Bildstatistik · Rotator · StarMessage-Verlauf (Zeile 520 px, Verlauf scrollt in der Karte).
- Diagramme: Antippen zeigt die Werte des Bildes (8 s). Vorige Session gestrichelt in `--muted`, ausgerichtet nach der Zeit
  seit Sessionbeginn. Bereiche, Grenzen, Kanäle und Markierungen aus den Einstellungen.

### 5.6 Kalender (Detail)
- Header: Zurück, Titel, Legende der Kalender mit Farben (ausgefallene mit „nicht abrufbar“ in `--warn`), im Demo-Modus „Demo-Daten“ in `--c2`, Abgerufen, Refresh, Nachtmodus
- **Links Woche oder Monat** mit gemeinsamem Kopf (`dn-calendar-head`): Zeitraum (Woche mit „KW 52“), „Heute“ (nur wenn ein
  anderer Tag gewählt ist), ‹ **Woche | Monat** › (88 px; ein Knopf, jedes Antippen schaltet um). Beim Öffnen immer die Woche;
  der gewählte Tag bleibt beim Umschalten
- **Woche** (`week-view.ts`, Anordnung in `week-layout.ts`): Montag bis Sonntag, oben ganztägige und mindestens 24 Stunden
  lange Termine als Balken (höchstens 3 Zeilen, sonst „+2“), darunter das Stundenraster ohne Scrollen: 7–21 Uhr, bei früheren oder
  späteren Terminen erweitert bis 0–24 Uhr. Gleichzeitige Termine nebeneinander, über Mitternacht auf beide Tage verteilt,
  kurze auf eine Textzeile gestreckt; vergangene in `--muted`, Linie bei der aktuellen Uhrzeit. Antippen einer Spalte wählt den Tag
- **Monat** (`month-view.ts`): immer sechs Wochen ab Montag,
  Randtage abgeschwächt. Je Tag zwei Termine (22 px) oder einer und „+N weitere“; ganztägige farbig hinterlegt, vergangene in
  `--muted`. Heute = Zahl auf `--c1`, gewählter Tag = Rahmen `--c1`
- **Rechts Tagesliste** (560 px, scrollt): gewählter Tag, auch ohne Termine, dann die Tage mit Terminen der nächsten 14 Tage;
  Zeiten, Farbe, Titel, Ort, Kalender, bei mehrtägigen „Tag 2 von 5“
- Ein Randtag wechselt den Monat; Blättern wählt den 1. des Monats bzw. den Montag der Woche, im aktuellen Monat bzw. in der aktuellen Woche heute

### 5.7 Kompaktes Layout (Handy, Tablet hochkant)
- Gilt, wenn die eingepasste Fläche unter Faktor 0,5 fiele und das Fenster höchstens 1000 px breit ist (`fitStage`). Die Bühne
  füllt dann das ganze Fenster: Handy hochkant 640 Entwurfspixel breit (22 px Schrift ≈ 13 px, 88 px Touch ≈ 54 px), sonst
  Faktor 0,62 und entsprechend breiter. Verkleinerte Fenster am PC ab 960 × 600 zeigen weiter die ganze Fläche
- Styles per **Container-Abfrage** auf die Bühne, nicht per `@media` (das sähe das Fenster statt der Entwurfspixel):
  `@container stage (max-width: 1700px)` = kompakt, `(max-width: 1200px)` = dazu eine Spalte (Handy hochkant)
- Verkleinert wird hier per `zoom`, nicht per `transform`: Android-Chrome wendet die Skalierung beim Abschneiden scrollender Bereiche
  sonst doppelt an (nur 60 % der Breite und Höhe sichtbar). Das zeigt nur echtes Android-Chrome (Handy oder Android-Emulator),
  nicht die Handy-Ansicht am PC
- Die Breite kommt aus `documentElement.clientWidth`, nicht aus `innerWidth`: Das melden Handy-Browser beim Laden teils zu groß, die
  Kacheln ragten dann rechts hinaus. Karten auch mit 130 % Schrift prüfen (`text-size-adjust`), manche Browser vergrößern sie selbst
- Es scrollt nur die Seite (`dn-home`, `dn-plugin-detail-page`, `dn-settings-page`); `.scroll`-Bereiche in den Karten wachsen mit
- **Übersicht**: alle Kacheln auf einer Seite, untereinander bzw. zu zweit; kein Wischen, keine Seitenpunkte, kein Platzhalter.
  Zurück aus einer Detailansicht steht sie an derselben Stelle (`HomePager.scrollTop`)
- **Kopf**: Zurück nur als Pfeil, Untertitel und Abrufzeit darunter. **Diagramme**: Werte nach dem Antippen über dem Diagramm,
  senkrechtes Wischen scrollt die Seite
- **Kalender**: Woche mit gekürzten Titeln, Monat mit farbigen Strichen statt Text; die Einzelheiten stehen in der Tagesliste darunter
- **Einstellungen**: Plugin-Auswahl über der Konfiguration statt links daneben

---

## 6. Toyota-API → UI-Mapping

| Endpunkt | Felder | Verwendung |
|---|---|---|
| `GET /v1/vehicle/electric/status` | `batteryLevel`, `chargingStatus`, `evRange`, `evRangeWithAc`, `lastUpdateTimestamp`, `dcmTimestamp`, `remainingChargeTime` (min, nur beim Laden) | Ladestand, Lädt/Lädt nicht, Reichweite ohne/mit Klima, Datenalter, „Voll voraussichtlich …“ |
| `POST /v2/remote/electric/realtime-status` | ohne Inhalt; Antwort nur `status.messages[]` (Auftrag angenommen) | Fahrzeug nach dem Ladestand fragen, siehe „Abfrage beim Fahrzeug“ |
| `GET /v3/telemetry` | `odometer`, `batteryLevel`, `distanceToEmpty`, `chargingStatus`, `timestamp` | Kilometerstand; Snapshot für SQLite-Verlauf |
| `GET /v1/location` | `vehicleLocation.latitude/longitude`, `displayName` („Last Parked"), `locationAcquisitionDatetime` | Karte, „Zuletzt geparkt seit …" |
| `GET /v1/vehicle/status` (`serviceIdentifier: vehicle-status-service`; Beispiel `vehicle-status.json`) | `doors.*.lockStatus/openStatus` (driver, passenger, rearLeft, rearRight, rearBack, hood), `windows.*`, `lights.*`, `rearSeatReminder`, `lastUpdateTimestamp` | Fahrzeug-Felder Türen/Fenster/Motorhaube/Licht, Rücksitz-Erinnerung |
| `GET /v1/vehiclehealth/status` | `warning[]`: `wngcode`, `wngdesc`, `wngfilterType`, `severity`, `wngdcmtime` | Warnbanner (z. B. TIRW = Reifendruck-Warnsystem), Hinweis-Zähler auf Kachel |
| `GET /v1/vehicle/climate-status` | `payload.status` (`stopped` …) | Klima-Feld (nur Anzeige) |
| `GET /v1/servicehistory/vehicle/summary` | `serviceHistories[]`: `serviceDate`, `serviceCategory`, `serviceProvider`, `mileage` | Verlauf → Tab „Service" (RPR = Reparatur; **VDE vermutlich Fahrzeugübergabe – prüfen**) |
| `GET /v2/notification/history` | `payload[].notifications[]`: `title`, `message`, `messageKey`, `category`, `notificationDate`, `isRead` | Verlauf → Tab „Meldungen" (VIN-Präfix aus `message` entfernen, nach Tag gruppieren) |

`messageKey`-Mapping (bisher gesehen):
- `vehilclestatus_notification_charge_interrupted` (Tippfehler im Original!) → „Ladevorgang unterbrochen", Kategorie Laden, Farbe `--c2`
- `vehiclestatus_notification_charge_complete` → „Vollständig geladen“, Kategorie Laden, Farbe `--c2`
- `vehiclestatus_alert_door_unlocked_multiple` → „Fahrzeug nicht verriegelt", `--warn`
- `vehiclestatus_alert_door_open_rear_back` → „Heckklappe geöffnet", `--warn`
- `vehiclestatus_alert_door_open_driver` → „Fahrertür geöffnet", `--warn`
- `vehiclestatus_alert_multipleitems` → „Mehrere Fahrzeugwarnungen", `--warn`
- Unbekannte Keys: `title` + bereinigte `message` anzeigen

**Nicht in der API** (nicht anzeigen, bis eine Quelle existiert): Ladeleistung (kommt jetzt von der Wallbox, PV-Plugin
Abschnitt 6a), Ladeziel, Innen-/Außentemperatur, Klima-Timer, Reifendruck pro Rad, Adresse zum Standort (wäre Reverse-Geocoding, z. B. OSM/Nominatim, mit Caching).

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
| `Username`, `Password` | MyToyota-Konto – in den Einstellungen (verschlüsselt, Abschnitt 7a) oder per `dotnet user-secrets --project src/Deneb.Host` bzw. Umgebungsvariablen (`Toyota__Password`), **nie** in appsettings |
| `ApiKey` | `x-api-key` der App – wie oben, Wert siehe Testprojekt |
| `Vin` | optional; leer = erstes Fahrzeug des Kontos. Wenn gesetzt, nur lokal |
| `BaseUrl`, `LoginUrl` | Basisadressen von API und Anmeldung (Standard wie oben) |
| `Brand`, `AppVersion`, `Region` | `T`, `2.26.1`, `EU` – `AppVersion` erhöhen, wenn Toyota die Version abweist (403 „… is not allowed“) |
| `OsName`, `OsVersion` | `Android`, `14` (Header `x-osname`, `x-osversion`) |
| `Headers:<Name>` | zusätzliche Header je Anfrage, überschreiben die Standard-Header |
| `Paths:<Endpunkt>` | Pfade, Standard wie in der Tabelle oben, dazu `Paths:Vehicles` und `Paths:ElectricStatusRequest` (leer = das Fahrzeug nie fragen) |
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
- **Abfrage beim Fahrzeug** (`VehicleReportRequester`): Alle GET-Endpunkte liefern nur die letzte Meldung aus der Cloud. Nach
  dem normalen Abruf fragt das Plugin bei Bedarf das Fahrzeug, wartet auf einen neuen `dcmTimestamp` und ruft dann alles
  noch einmal ab. Gemessen am 26.12.2026 beim Laden: Antwort nach rund 20 s; im Stand noch nicht gemessen.
  - Gefragt wird, wenn der Nutzer aktualisiert (`IPluginUserRefresh`), wenn die Wallbox „lädt“ meldet
    (`IVehicleChargingSignal`, vom PV-Plugin; fällt beim nächsten Abruf auf) und das Fahrzeug sich seitdem nicht gemeldet hat,
    oder wenn es laut Toyota lädt und die letzte Meldung über 30 min alt ist. Sonst nie: Laut pytoyoda entlädt häufiges
    Fragen die **12-V-Batterie**.
  - Grenzen: `MinInterval` zwischen zwei Abfragen; nach 3 Abfragen ohne Antwort keine automatischen mehr bis zur nächsten
    Meldung. Ohne Antwort oder bei einem Fehler gilt der Stand der Cloud, der Refresh schlägt dadurch nicht fehl (Warnung im Log).
  - Mit Testdaten (`Toyota:Mode` = `Fake`) wird nie gefragt.
- **Laufleistung** (`Mapping/MileageBuilder`, berechnet in `AutoPlugin` nach dem Verlaufseintrag): Vertragsjahre und
  -monate ab `Mileage:StartDate` (Kalendertage in Europe/Berlin; Monate immer vom Starttag aus gezählt, bei Start am 1.
  = Kalendermonat), Monatskontingent = Jahr / 12. Gefahren = aktueller Kilometerstand − Stand zu Beginn des Zeitraums:
  am Starttag `StartOdometerKm`, sonst die letzte Meldung vor Mitternacht aus dem Verlauf
  (`ITelemetrySnapshotStore.FindOdometerAsync`; ersatzweise die erste danach → `countedFrom` später als `start`).
  Prozent abgerundet, `warning` ab `WarnAtPercent`. Lesefehler im Verlauf: nur der betroffene Zeitraum fehlt.
- Konfiguration, Abschnitt `Auto`: `PollInterval` (Standard 15 min), `DatabasePath` (Standard `data/auto.db`,
  relativ zum Content-Root; auf dem Pi besser absolut, z. B. `/var/lib/deneb/auto.db`), dazu `Mileage`
  (in `appsettings.json`) und `VehicleRequest`; ungültige Werte lassen den Start scheitern:

| Schlüssel | Bedeutung |
|---|---|
| `Mileage:StartDate` | Erster Tag des ersten Vertragsjahres, z. B. `2026-12-01`. Leer = keine Laufleistungs-Karte |
| `Mileage:AnnualLimitKm` | erlaubte km je Vertragsjahr (Standard 15000); je Monat ein Zwölftel |
| `Mileage:WarnAtPercent` | ab diesem Anteil rot (Standard 80, 1–100) |
| `Mileage:StartOdometerKm` | Kilometerstand am Starttag (hier 0: Übergabe am 03.12.2026 mit 0 km). Leer = erste Meldung im Verlauf |
| `VehicleRequest:Enabled` | das Fahrzeug bei Bedarf selbst fragen (Standard `true`) |
| `VehicleRequest:MinInterval` | Mindestabstand zweier Abfragen (Standard 2 min, mindestens 1 min) |
| `VehicleRequest:AnswerTimeout`, `AnswerCheckInterval` | Wartezeit auf die Antwort (Standard 60 s, 10–90 s) und Abstand des Nachsehens (5 s) |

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

| `GET /solar_api/v1/GetArchiveData.cgi` (`SeriesType=Detail`, `StartDate` = `EndDate` = Tag) | Kanäle siehe `FroniusArchiveChannels` | 5-Minuten-Werte vergangener Tage; nur bei Bedarf, siehe „Archiv“ |

- Hülle `{ Head: { Status: { Code, Reason }, Timestamp }, Body: { Data } }`; `Code ≠ 0` gilt als Fehler. Gelesen wird nur
  `Body.Data`. Seriennummern, `UniqueID` und `CustomName` (enthält den Anlagennamen) werden nie gelesen.
- Vorzeichen: `P_Grid` + = Bezug, − = Einspeisung; `P_Akku` + = Entladen, − = Laden; `Inverters.*.P` < 0 = der
  Wechselrichter nimmt Wechselstrom auf (Akku lädt aus dem Netz). Nachts sind viele Werte `null` → als 0 behandeln.
- **Hausverbrauch = `P_Grid` (Zähler) + Σ `Inverters.*.P` aller Anlagen**, nicht `P_Load`: Der Hybrid-Datamanager kennt
  `wr2` nicht und rechnet dessen Einspeisung als negativen Verbrauch heraus (`P_Load` wäre zu klein oder sogar positiv).
  Autarkie = 1 − Bezug / Verbrauch, Eigenverbrauch = 1 − Einspeisung / Erzeugung. Mit Wallbox ist das der
  **Gesamtverbrauch** (`loadW`); angezeigt wird `homeW` = Gesamt − Auto (nie unter 0), das Auto als `vehicleW`.
- Uhren der Geräte gehen unterschiedlich (Hybrid ca. 3 min vor) → Zeitpunkt der Messung ist unsere Abrufzeit.
- Eine Anlage gilt als erreichbar bis `StaleAfter` nach ihrem letzten erfolgreichen Power-Flow (überbrückt einzelne
  Aussetzer, der Hybrid hängt am WLAN). Fehlt eine, enthalten die Summen nur die übrigen (`complete: false`).
  Erst wenn keine erreichbar ist, schlägt der Refresh fehl. Tages-/Jahreszähler zählen nur, wenn der letzte Abruf
  am selben Tag bzw. im selben Jahr (Berlin) lag.
- **Verlauf**: Die Live-Werte werden zu 5-Minuten-Mitteln zusammengefasst (`History/PowerBucketAccumulator`), abgeschlossene
  Abschnitte in SQLite gespeichert (`History/SqlitePowerHistoryStore`, Tabelle `power_sample`, `PRAGMA user_version` = 4;
  2 = Spalte `vehicle_w`, 3 = Tabelle `archived_day`, 4 = Archivwerte aus Version 3 verworfen, weil sie Akkustrom als Erzeugung
  enthielten; ältere Dateien werden beim Start umgestellt).
  Beim Start werden die Abschnitte des Tages geladen; Tagesenergien im Verlauf werden daraus berechnet. Lücken (Dienst
  aus) füllt das Archiv. Schreib-/Lesefehler werden protokolliert, die Anzeige läuft weiter.
- **Archiv** (`History/PvArchive`, `Mapping/ArchiveMapper`): `GET /api/plugins/pv/detail/{yyyy-MM-dd}` liefert einen vergangenen
  Tag. Ist er nicht lückenlos aufgezeichnet, holt Deneb ihn einmal aus dem Archiv und merkt ihn sich in `archived_day`
  (frühestens 1 h nach Mitternacht). Lücken von heute füllt es einmal nach dem Start (`Pv:FillTodayFromArchive`).
  - Das Archiv ist langsam (Hybrid 10–15 s, `wr2` 4–5 s) und verklemmt sich bei gestapelten oder abgebrochenen Anfragen: immer
    nur ein Tag gleichzeitig, begonnene Abfragen laufen zu Ende, eigene Wartezeit (`ArchiveTimeout`), nach Fehlern 30 s Pause.
  - Zeitstempel = Sekunden nach der **Uhr** seit Mitternacht (bei der Zeitumstellung fehlt eine Stunde) und das **Ende** des
    Abschnitts; der letzte (23:55) fehlt daher im Archiv eines Tages. Nur Datumsangaben ohne Uhrzeit verwenden, Uhrzeiten
    verschiebt das Gerät. Speicherintervall 5 min vorausgesetzt.
  - Rechnung wie live: Verbrauch = Zählerdifferenz + Wechselstrom aller Anlagen; PV des Hybrids = Strom × Spannung von
    **„String 1“**. „String 2“ ist beim Hybrid der **Akku beim Entladen** (auch nachts, ~400 V), nie als PV zählen; beim Laden 0.
    Fehlt einer Anlage ein Abschnitt, entfällt er. Nicht im Archiv: Auto und Akkuleistung (`null`).
  - Eigene Messungen gehen vor (außer ohne Verbrauch, dann war der Hybrid weg). Archiv-Abschnitte haben `samples = 0`. Im
    Vergleich vom 23.12.2026 lagen Verbrauch und Netz bei 5–7 % Abweichung zur eigenen Aufzeichnung.
  - Reichweite (Stand 25.12.2026): `wr2` bis mindestens Juni 2023, der Hybrid erst ab 26.09.2026, 22:15 (alle Geräte, davor leer) –
    rund 90 Tage. Vermutlich überschreibt er ältere Werte laufend; zu prüfen, ob der Beginn mitwandert.
  - Die Schlüssel der Antwort enthalten **Seriennummern** (`meter:…`, `storage:…`): nie protokollieren oder ausliefern.
- Übersetzungen (`Mapping/PvLabels.cs`): `Battery_Mode` → Deutsch (unbekannte Werte unverändert), `StatusCode` → Zustand
  (0–6 Start, 7 Betrieb, 8 Standby, 9 Update, 10 Fehler).

Konfiguration, Abschnitt `Fronius`:

| Schlüssel | Bedeutung |
|---|---|
| `Mode` | `Live` (Standard, auch in `appsettings.Development.json`: der Entwicklungsrechner steht im Heimnetz) oder `Fake` (liest Dateien statt der Geräte; die Host-Tests setzen `Fake` mit den anonymisierten Fixtures) |
| `FakeDataPath` | Ordner für `Fake`, relativ zum Content-Root, darin je Anlage ein Unterordner `<Id>/`. Entwicklung: die Fixtures; echte Dateien lokal: `"../../samples/fronius"` |
| `Systems:<n>:Id` / `Name` / `BaseUrl` | Anlagen in Anzeige-Reihenfolge; Id wie Plugin-Ids, eindeutig; `BaseUrl` nur bei `Live` Pflicht |
| `Timeout`, `ArchiveTimeout` | je Anfrage, Standard 10 s bzw. 60 s (Archiv) |

Die beiden Adressen im Heimnetz stehen in `appsettings.json` (private IPs, keine Zugangsdaten). Ändern sie sich,
dort anpassen oder per Umgebungsvariable überschreiben (`Fronius__Systems__0__BaseUrl`). Am besten im Router feste
Adressen für beide Datamanager vergeben.

Abschnitt `Pv`: `PollInterval` (Standard 15 s), `FillTodayFromArchive` (Standard `true`), `DeviceInfoInterval` (5 min), `StaleAfter` (2 min),
`DatabasePath` (Standard `data/pv.db`; auf dem Pi z. B. `/var/lib/deneb/pv.db`). Mit Testdaten (`Fronius:Mode` oder
`Wattpilot:Mode` = `Fake`) schreibt das Plugin in eine eigene Datei daneben (`pv.fake.db`), damit sie nie im echten Verlauf landen.

### Wallbox (Fronius Wattpilot, `src/Deneb.Plugins.Pv/Wattpilot/`)

Der Wattpilot gehört nicht zur Solar API; Solar.web bekommt seine Werte über die Fronius-Cloud. Lokal gibt es nur die
**inoffizielle WebSocket-Schnittstelle** der Wattpilot-App (`ws://<Adresse>/ws`, dokumentiert von Open-Source-Projekten
wie wattpilot-api). Deneb liest nur, sendet nie Befehle. Geprüft am 26.12.2026: Beide Datamanager kennen keine Wallbox (nur
einen Zähler am Netzanschluss), und die Schnittstelle liefert laut Doku nur Ist-Werte und Zähler, keine früheren Ladevorgänge.

- Ablauf: Gerät schickt `hello` (Seriennummer, `devicetype`, Firmware) und `authRequired` (`token1`, `token2`, ggf. `hash`);
  Antwort `auth` mit `token3` und `hash = sha256hex(token3 + token2 + sha256hex(token1 + Schlüssel))`. Schlüssel:
  **PBKDF2** (`base64(PBKDF2-HMAC-SHA512(Passwort, Seriennummer, 100000, 256 Byte))[:32]`) oder beim **Wattpilot Flex**
  **bcrypt** (SHA256-Hex des Passworts, Salz `$2a$08$` + Ziffern der Seriennummer, Paket `BCrypt.Net-Next`). Verfahren:
  `hash` aus `authRequired`, sonst nach `devicetype`; wird ein geratenes abgelehnt, einmal das andere. Danach `fullStatus`
  (in Teilen) und laufend `deltaStatus` mit den geänderten Werten.
- Gelesen (`WattpilotStatus`): `car` (1 kein Auto, 2 lädt, 3 angesteckt/wartet, 4 fertig, 5 Fehler), `nrg[11]` Leistung W,
  `nrg[4..6]` Ströme, `wh` seit dem Anstecken, `eto` Zählerstand, `lmo` Lademodus (3 Standard, 4 Eco, 5 Nächste Fahrt),
  `acu`, `amp`, `alw`, `err`. Seriennummer, Passwort und Schlüssel werden nie protokolliert oder ausgeliefert.
- `WattpilotConnection` (Hintergrunddienst): **eine** dauerhafte Verbindung (das Gerät verträgt nur wenige), Anmeldung +
  erster Status innerhalb `ConnectTimeout`, danach getrennt, wenn `IdleTimeout` lang nichts kommt (der Wattpilot meldet nur
  Änderungen). Neu verbinden nach `ReconnectDelay`, nach abgelehntem Passwort erst nach `AuthRetryDelay`. Neue Adresse oder
  neues Passwort in den Einstellungen → sofort neu verbinden. Ohne Verbindung bleibt der letzte Stand mit Grund (`lastError`).
- Das PV-Plugin übernimmt bei jedem Abruf den aktuellen Stand (`IWattpilotSource.Current`). Aktuell = verbunden mit Status;
  sonst `vehicleW = null`, Hausverbrauch = Gesamtverbrauch, Auto-Karte „Getrennt“. Im Verlauf wird `vehicle_w` gemittelt.
- Dem Auto-Plugin meldet `WattpilotChargingSignal` (`IVehicleChargingSignal`), dass gerade ein Auto lädt; ohne Verbindung nie.
- Kachel `vehicle` (`PvVehicleSummary`: Zustand, Leistung, seit Anstecken), Detail `vehicle` (`PvVehicleInfo`), Verlauf
  `homeW`/`vehicleW` je Punkt und `vehicleWh` am Tag; `vehicle` ist `null`, solange keine Wallbox eingerichtet ist.

Konfiguration, Abschnitt `Wattpilot` (Adresse und Passwort in den Einstellungen, Abschnitt 7a – nie in appsettings):

| Schlüssel | Bedeutung |
|---|---|
| `Mode` | `Live` (Standard) oder `Fake` (liest `hello.json` und `fullStatus.json` aus `FakeDataPath`; Host-Tests und Vorschau) |
| `Address` | `http://<IP>` des Wattpilot im Heimnetz (feste Adresse im Router vergeben); leer = keine Wallbox |
| `Password` | Passwort aus der Wattpilot-App (nicht das Fronius-Konto) |
| `Name` | Anzeigename, Standard „Wallbox“ |
| `ConnectTimeout`, `IdleTimeout`, `ReconnectDelay`, `AuthRetryDelay` | 15 s, 5 min, 30 s, 5 min |

---

## 6b. Astro-Plugin (`src/Deneb.Plugins.Astro/`)

Die Daten sendet das N.I.N.A.-Plugin StarMessenger („Send Data to StarBoard“). Für die Entwicklung gibt es Demo-Daten.

- **Absender** (Repo `NINA.StarMessenger`, Branch `feature/StarMessenger_2_0_0`, Ordner `StarBoard/`): unabhängig vom
  Sequencer, nur in den Plugin-Optionen eingestellt (Adresse, Schlüssel, optional Vorschaubild). Zwischenspeicher auf der
  Platte, automatische Wiederholung, Button für ältere Sessions. Sendet Bilder, Vorschau und StarMessages, **nicht** die
  aktiven Bedingungen: `thresholds` bleiben leer, Grenzen gelten aus den Astro-Einstellungen.

- **Empfang** (`StarMessenger/`, Vertrag `docs/api/starmessenger-ingest.md`): `PUT /api/starmessenger/v1/images/{guid}`,
  `…/preview`, `/messages/{guid}`, `/conditions`, dazu `GET /status`. Einziger Teil der API mit Schlüssel (`Bearer`,
  `Astro:ApiKey`): 401 falsch, 503 nicht eingerichtet. Kennungen vergibt das Plugin, Wiederholen ersetzt nur.
- **Speicherung** (`SqliteAstroStore`): alle Bilder und StarMessages in `astro.db` (`PRAGMA user_version` = 1), ohne
  Löschfrist; Vorschauen nur vom letzten Bild je Session. `StarMessengerAstroSource` liest nur neu, wenn etwas eintraf.
  StarMessages enthalten keine Messwerte, nur
  die Bildkennung; den auslösenden Wert (`actual`) liest der Store beim Laden aus dem Bild. „Läuft“ bis 15 min + 2 Belichtungszeiten nach dem letzten Bild. Grenzen aus den Bedingungen, die strengste gilt.

- **Datenmodell** (`Model/AstroViewModels.cs`, Beispiele `docs/api/astro-*.json`): Das Backend liefert **Rohwerte je
  gespeichertem Bild** (wie StarMessenger sie in die StarMessage schreibt: HFR, Sterne, RMS Total/RA/Dec, Mittelwert,
  Median, Min, Max, Std.-Abw., MAD, Temperatur, Himmelsqualität, Bortle, Fokus-, Rotorposition …), die gesendeten
  StarMessages mit ihren erfüllten Bedingungen, die Grenzwerte aus den StarMessenger-Bedingungen (`thresholds`), die direkt
  vorige Session (`compare`, `compareFrames`) und eine Vorschau des letzten Bildes (`previewDataUrl`).
  Kachel: Kurzform je Bild (`AstroFrameSummary`), ohne Meldungen und Vorschau.
- **Alles Weitere rechnet das Frontend** (Port von StarBoards `view-model.ts`): Zeiträume, Kennzahlen, Diagramme,
  Ausreißer, Filter-Abschnitte – weil Grenzen, Zeitraum und Kanäle Anzeige-Einstellungen sind (im Host gespeichert,
  der Zeitraum je Gerät). Das Backend speichert sie nur und wertet sie nicht aus; `AstroPrefs` (`prefs.ts`) übernimmt
  daraus nur gültige Werte, Unbekanntes fällt auf den Standard zurück.
- **Sessions** (`Mapping/AstroSessionSplitter`): Die Quelle liefert nur Aufnahmen; das Plugin teilt sie bei > 4 h zwischen
  Ende eines Bildes und Beginn des nächsten (`MaxGap`) oder bei neuem Ziel (fehlender Zielname zählt nicht). Id = Beginn des
  ersten Bildes in UTC. `/detail` = neueste Session samt Liste aller (`sessions`), `/detail/{id}` = eine bestimmte.
  `session` ist `null`, solange es kein Bild gibt.
- Quelle: `Source/IAstroSource` (`LoadAsync` → `AstroSnapshot` mit allen Aufnahmen, auch früherer Nächte). `NoAstroSource` (`source:
  "None"`) zeigt „Nicht verbunden“; `StarMessengerAstroSource` das Empfangene; `Demo/DemoAstroSource` erzeugt eine Nacht mit M 33 (100 Bilder bis jetzt, eins je
  2:15 min, Wolken- und Windphase, drei StarMessages, SVG-Vorschau) und sechs frühere
  Sessions (technische Pause, Zielwechsel, lange Lücke). Weitere Quelle = neue
  Implementierung von `IAstroSource` + Eintrag in `AstroMode`.

Konfiguration, Abschnitt `Astro`: `Mode` = `Live` (Standard, Produktion), `Demo` (in `appsettings.Development.json` und in den
Host-Tests; empfängt nichts) oder `Off`, `PollInterval` (Standard 1 min), `DatabasePath` (Standard `data/astro.db`, auf dem Pi
`/var/lib/deneb/astro.db`), `ApiKey` (nur über die Einstellungen, Abschnitt 7a).

---

## 6c. Kalender-Plugin (`src/Deneb.Plugins.Calendar/`)

Ruft je Kalender die geheime iCal-Adresse ab (bei Google: Einstellungen → Kalender → „Kalender integrieren“ → „Privatadresse
im iCal-Format“). Nur lesend.

- `Source/ICalendarSource.LoadAsync` liefert einen `ICalendarSnapshot`: Kalender und Termine für beliebige Zeiträume
  (Serientermine aufgelöst). Das Blättern fragt nur diesen Stand, nie die Quelle. Neue Quelle = neue Implementierung + Eintrag
  in `CalendarMode`.
- **Abruf** (`Feeds/FeedCalendarSource`): alle Kalender parallel, höchstens 32 MB je Kalender, Stand nur im Speicher. Fällt einer
  aus, bleiben seine letzten Termine, der Grund steht in `calendars[].error`. Der Refresh schlägt dabei nie fehl, auch wenn
  alle ausfallen – sonst zeigte die Oberfläche nach einer Änderung in den Einstellungen weiter den alten Stand.
- **Die Adresse ist das Geheimnis**: nur https (`webcal://` = https; http nur auf demselben Gerät), nie protokollieren. Der
  HTTP-Client schreibt Adressen von sich aus ins Protokoll → `RemoveAllLoggers()`. Fehlermeldungen von `Ical.Net` zitieren
  Kalenderzeilen → werden nicht weitergereicht.
- Name: aus den Einstellungen, sonst `X-WR-CALNAME`. Google nennt den Hauptkalender nach der E-Mail-Adresse → dann „Kalender 1“.
- **Lesen** (`Feeds/CalendarFeed`, Paket `Ical.Net`): Einzeltermine einmal umgerechnet, Serien je Zeitraum aufgelöst. Geänderte
  Termine einer Serie (`RECURRENCE-ID`) behandelt Deneb selbst als Einzeltermine und lässt den ursprünglichen Zeitpunkt aus;
  so stimmen auch in andere Monate verschobene. Abgesagte (`STATUS:CANCELLED`) entfallen. Zeiten ohne Zone gelten in Berlin.
  Unlesbare Termine (unbekannte Zeitzone, Regel ohne Treffer) werden übersprungen und gezählt protokolliert.
  Abgelehnte Einladungen erscheinen weiterhin: Der Kalender sagt nicht, welcher Teilnehmer man selbst ist.
- Gemessen am PC: 6.000 Termine und 300 Serien seit 2010 brauchen rund 0,9 s zum Lesen und unter 0,2 s je Monat.
- `CalendarEvent`: mit Uhrzeit `start`/`end` in UTC, ganztägig `null`; immer dazu `firstDay`/`lastDay` (Berlin,
  einschließlich; Ende um Mitternacht zählt zum Vortag).
- `/tile` = heute und 30 Tage (von heute alle, danach höchstens 12), `/detail` = aktueller Monat, `/detail/2027-01` = ein
  anderer (± 10 Jahre): Kalenderblatt und zwei Wochen danach. Welcher Termin der nächste ist, rechnet das Frontend minütlich.
- Konfiguration, Abschnitt `Calendar`: `Mode` = `Live` (Standard, auch in der Entwicklung; ohne Adresse „Noch kein Kalender
  eingerichtet“), `Demo` (Host-Tests, Vorschau) oder `Off`, `PollInterval` (Standard 5 min), `Timeout` (30 s),
  `Calendars:<1–8>:Address` / `:Name` (nur über die Einstellungen, Abschnitt 7a). Die Plätze sind bewusst Schlüssel statt
  Listenindex: Nach dem Entfernen eines Kalenders behalten die anderen ihren Platz.

---

## 7. Deployment

- **Pi installieren/aktualisieren** (Details `deploy/README.md`): `.\deploy\publish.ps1` baut Angular und den Host
  (`linux-arm64`, self-contained) nach `artifacts\deploy\deneb`; per `scp` auf den Pi, dort `sudo bash ~/deneb/install.sh`.
  Ergebnis: systemd-Dienst `deneb` (Restart=always) als Konto `deneb`, Programm `/opt/deneb`, Daten `/var/lib/deneb`,
  eigene Werte `/etc/deneb/deneb.env`. Kestrel auf Port 5000 aller Adressen (`Urls` in `appsettings.json`: `http://*:5000`),
  damit andere Geräte im Heimnetz zugreifen können. Nur `localhost`: `Urls=http://localhost:5000` in `deneb.env`.
  Nie per Portfreigabe ins Internet (keine Anmeldung).
- Zugangsdaten auf dem Pi: in den Einstellungen erfassen (verschlüsselt, Schlüsselbund an das Gerät gebunden, Abschnitt 7a) –
  nie in `appsettings.json`. user-secrets gibt es dort nicht (nur Entwicklung).
- **Kiosk** (einmalig `sudo bash ~/deneb/kiosk-install.sh` als Desktop-Benutzer, Details `deploy/README.md`): Zeile
  `/usr/local/bin/deneb-kiosk &` in `~/.config/labwc/autostart`, raspi-config: Desktop-Autologin (`B4`), kein Blanking.
  `deneb-kiosk` wartet auf den Dienst und startet Chromium (`--kiosk`, eigenes Profil `~/.config/deneb-kiosk`,
  `--password-store=basic`, kein Wischen zurück, kein Pinch-Zoom) mit `http://localhost:5000/?kiosk`, nach Absturz neu.
- Mauszeiger: blendet die App per `cursor: none` aus (`KioskMode`), nicht labwc – dessen `HideCursor` hält nur bis zur
  nächsten Berührung, weil Raspberry Pi OS Touch als Maus weitergibt.
- **Abdunkeln bei Inaktivität** (`src/Deneb.Host/Display/DisplayBacklight.cs`): schreibt `brightness` unter `/sys/class/backlight`
  (Waveshare-DSI: 0–255). Abschnitt `Display`: `DimLevel` (Standard 3), `BacklightPath` (leer = nie ändern). Beim Start und Beenden des
  Dienstes wird es hell, sonst bliebe es nach einem Absturz dunkel oder systemd merkte sich den dunklen Wert. Rechte: udev-Regel
  `99-deneb-backlight.rules` (Gruppe `video`), dazu `SupplementaryGroups=video` und `ReadWritePaths=-/sys/devices` im Dienst.
  Ohne regelbares Display (Windows, HDMI) passiert nichts. Nachts nach Uhrzeit dimmen ist noch offen.
- **Diashow** (`Display/SlideshowFolder.cs`, `SlideshowEndpoints.cs`): Ordner `Slideshow:Path` (Standard `data/bilder`, auf dem Pi
  `/srv/deneb/bilder`, legt `install.sh` an: gehört dem installierenden Benutzer, Gruppe `deneb` liest), auch Unterordner; JPG, PNG, WebP,
  AVIF, GIF, BMP, kein HEIC. `GET /api/slideshow` → `{ path, count }` von überall; die Bilder selbst (`/images`, `/image?name=…`) nur vom
  Gerät selbst, sonst 403 – ohne Anmeldung sähe sonst das ganze Heimnetz die Fotos. `no-store`, damit Chromium sie nicht noch einmal auf
  die SD-Karte schreibt. Helligkeit dabei `max_brightness`, danach wieder die vorherige.
- **Herunterfahren** (`src/Deneb.Host/Power/`): `systemctl poweroff` als Konto `deneb`; erlaubt durch die polkit-Regel
  `50-deneb-poweroff.rules` (nur Ausschalten, kein Neustart). `sudo` ginge wegen `NoNewPrivileges` nicht. Nur mit `Power:AllowPowerOff`
  (Standard `false`, gesetzt in `deneb.service`), sonst 404 – ein Klick beim Entwickeln soll nicht den PC ausschalten. Nur vom Gerät selbst
  (sonst 403) und nur als JSON. `install.sh` fragt mit `CanPowerOff` nach, ob die Regel greift.
- Zugangsdaten vom PC aus per SSH-Tunnel eingeben (`ssh -L 5000:localhost:5000 …`, dann http://localhost:5000/settings).
- Entwicklung unter Windows: Angular im Browser mit Viewport 1920 × 1200 testen (kleinere Fenster zeigen die Fläche verkleinert), dazu 390 × 844 für das
  kompakte Layout (5.7)
- Windows: Beim ersten Start fragt die Firewall, ob der Host im Netz erreichbar sein darf → für **private Netzwerke**
  zulassen. Sonst einmalig in einer Administrator-PowerShell:
  `New-NetFirewallRule -DisplayName "Deneb (TCP 5000)" -Direction Inbound -Protocol TCP -LocalPort 5000 -Action Allow -Profile Private`
- Backend lokal: `dotnet run --project src/Deneb.Host` (→ http://localhost:5000), Tests: `dotnet test`
- Frontend (in `web/`, einmalig `npm ci`): `npm start` (→ http://localhost:4200, Proxy für `/api` und `/hubs` auf
  Port 5000, Backend muss laufen), `npm test` (alle sechs Projekte), `npm run build` (→ `src/Deneb.Host/wwwroot`,
  danach liefert der Host die App unter http://localhost:5000 aus)
- Bis das Angular-Build in `wwwroot` liegt, warnt der Host beim Start „WebRootPath was not found“ – erwartet.
- NuGet: Auf nuget.org ist bereits .NET 11 aktuell. `Microsoft.AspNetCore.*`-/`Microsoft.Extensions.*`-Pakete
  daher mit Version `10.0.x` hinzufügen (`dotnet add package … --version 10.0.14`), sonst NU1202.

---

## 7a. Gespeicherte Zugangsdaten (`src/Deneb.Host/Settings/`)

Umgesetzt (18.12.2026):

- Plugins melden ihre Felder über `IPluginCredentials` (`Deneb.Plugins.Abstractions`): Konfigurationsschlüssel, Bezeichnung,
  Art (`Secret` – nie ausgeliefert, `Identifier` – nur gekürzt, `Address` – im Klartext und als http(s)-URL geprüft,
  `SecretAddress` – als https-/webcal-URL geprüft, nie ausgeliefert, `Text` – im Klartext). `Group` fasst Felder zusammen.
  Auto: `Toyota:Username`, `Toyota:Password`, `Toyota:ApiKey`. PV: `Fronius:Systems:<n>:BaseUrl` je Anlage, dazu optional
  `Wattpilot:Address` (Adresse) und `Wattpilot:Password` (Geheimnis). Astro: `Astro:ApiKey` (Art `Generated` – der Host
  erzeugt ihn, 125 Bit, und zeigt ihn genau einmal). Kalender: `Calendar:Calendars:<n>:Address` und `:Name`.
- `ProtectedSettingsStore` schreibt alle gespeicherten Werte als **eine** mit ASP.NET Core Data Protection verschlüsselte
  Datei (AES-256-CBC + HMACSHA256): `Settings:Path` (Standard `data/settings.dat`), Schlüsselbund `Settings:KeysPath`
  (Standard `data/keys`), beide relativ zum Content-Root und per `.gitignore` ausgeschlossen. Schreiben atomar (temporäre
  Datei, `fsync`, umbenennen); unter Linux Datei 600 und Schlüsselordner 700 schon beim Anlegen.
- Schlüsselbund: mit dem Zertifikat aus `Settings:KeyCertificatePath` verschlüsselt (PEM mit Zertifikat und privatem
  RSA-Schlüssel; auf dem Pi, siehe unten). Ohne: unter **Windows** DPAPI (an das Benutzerkonto gebunden), unter **Linux**
  nur die Dateirechte (der Host warnt beim Start).
- `ProtectedSettingsProvider` hängt die Werte als **letzte Konfigurationsquelle** an: Sie überschreiben appsettings,
  user-secrets und Umgebungsvariablen; „Entfernen“ (`""`) fällt auf diese zurück. Plugins lesen wie bisher per
  `IOptionsMonitor<T>`; die Toyota-Sitzung meldet sich bei geänderten Zugangsdaten sofort neu an (auch während der
  10-Minuten-Pause), das PV-Plugin nimmt neue Adressen beim nächsten Abruf. Nach dem Speichern stößt der Host einen Refresh an.
- Unlesbare Datei (Schlüssel weg): Der Host startet ohne gespeicherte Werte, protokolliert einen Fehler und hebt die alte
  Datei beim nächsten Speichern als `settings.dat.unreadable` auf. Werte werden nie protokolliert, nur die Schlüssel.
- Schutz gegen fremde Webseiten: `PUT` nur mit JSON (kein Formular-Post ohne CORS-Vorabfrage), Steuerzeichen werden abgewiesen
  (Header-Injection über `x-api-key`). Keine Anmeldung: Wer den Host erreicht, kann Werte **überschreiben**, aber nicht lesen.

Auf dem Pi umgesetzt (18.12.2026, Vorschläge 1 + 2; Dateien und Anleitung in `deploy/README.md`):

1. **Dienstkonto `deneb`** ohne Login; Programm in `/opt/deneb` (gehört root, schreibgeschützt), Daten in `/var/lib/deneb`
   (`StateDirectory=deneb`, `StateDirectoryMode=0700`, `UMask=0077`), systemd-Härtung (`ProtectSystem=strict`,
   `ProtectHome=yes`, `NoNewPrivileges=yes`, `PrivateTmp=yes`, keine Capabilities …). Der Kiosk-Benutzer kann nichts davon lesen.
2. **Schlüsselbund an das Gerät gebunden:** `install.sh` erzeugt einmalig ein selbst signiertes RSA-Zertifikat (in `/run`,
   also nur im Arbeitsspeicher) und verschlüsselt es mit `systemd-creds encrypt` nach `/etc/deneb/deneb-keys.pem.cred`.
   systemd entschlüsselt es beim Start (`LoadCredentialEncrypted=`) mit `/var/lib/systemd/credential.secret` (nur root; der Pi
   hat kein TPM) und reicht den Pfad als `Settings:KeyCertificatePath=%d/deneb-keys.pem` weiter. Der Host verschlüsselt damit
   jeden Schlüssel (`ProtectKeysWithCertificate`); ist der Pfad gesetzt, die Datei aber nicht lesbar, startet er nicht.
   Schlüssel von vor dem Zertifikat meldet er als Warnung.

Was das schützt und was nicht: Kopien oder Backups von `/var/lib/deneb` und `/etc/deneb` sind ohne den Geräteschlüssel
wertlos, andere Benutzer und Programme auf dem Pi kommen nicht heran. **Nicht** geschützt: root auf dem Pi und eine
vollständige Kopie der SD-Karte (enthält `credential.secret`). Stärker ginge es mit dem gerätefesten OTP-Schlüssel von
Pi 4/5 (`rpi-otp-private-key`, nicht umkehrbar) – bewusst nicht umgesetzt.

Nicht gewählt: Zugangsdaten nur per `systemd-creds` / `EnvironmentFile` (Änderungen nur per SSH). **Transport:** Eingabe
am Pi selbst (localhost) oder per VPN; über das Heimnetz läuft HTTP unverschlüsselt (HTTPS wäre ein späterer Schritt).

## 7b. Anzeige-Einstellungen (`src/Deneb.Host/Settings/PluginPreferencesStore.cs`)

Umgesetzt (18.12.2026), genutzt vom Astro-Plugin und von den allgemeinen Einstellungen (Schlüssel `$general`, 5.4):

- Je Plugin ein JSON-Objekt, dessen Inhalt nur das Frontend kennt (Endpunkte siehe Abschnitt 3). Der Host prüft nur, dass
  es ein Objekt und höchstens 16 KiB groß ist; jedes Plugin übernimmt beim Lesen nur gültige Werte.
- Eine Datei für alle Plugins: `Settings:PreferencesPath` (Standard `data/preferences.json`, relativ zum Content-Root,
  per `.gitignore` ausgeschlossen; auf dem Pi `/var/lib/deneb/preferences.json`, gesetzt in `deneb.service`). Lesbares
  JSON, Schreiben atomar wie bei den Zugangsdaten (`AtomicFile`).
- **Unverschlüsselt** – nie Zugangsdaten darin ablegen, die gehören in `IPluginCredentials` (7a). Dafür überstehen die
  Einstellungen einen Gerätewechsel und lassen sich von Hand sichern.
- Unlesbare Datei: Der Host startet mit leeren Einstellungen (Plugins zeigen ihre Standardwerte), protokolliert einen
  Fehler und hebt die alte Datei beim nächsten Speichern als `preferences.json.unreadable` auf.
- Keine Anmeldung: Wer den Host erreicht, kann die Einstellungen lesen und ändern. `PUT` nur mit JSON (wie bei 7a).
- Werte, die das **Backend** braucht (Abrufintervall, Laufleistung), gehören nicht hierher: Diese Datei ist keine
  Konfigurationsquelle (siehe Abschnitt 8).

## 8. Offene Punkte

- [ ] Toyota: Anmeldung mit echten Zugangsdaten im Dauerbetrieb beobachten (Token-Laufzeit, Erneuerung, ob Toyota
      zusätzliche Schritte wie einen Bestätigungscode verlangt – dann meldet die Sitzung „nicht abgeschlossen“)
- [ ] Bedeutung von Service-Kategorie `VDE` klären
- [ ] Kartendarstellung: Offline-Kachel / OSM-Tiles / statisches Bild? (Mockup zeigt stilisierte Karte; umgesetzt ist
      vorerst genau diese schematische Karte mit Pin in der Mitte, Koordinaten darunter)
- [ ] StarMessenger 2.0.0: Versand („Send Data to StarBoard“) in einem echten N.I.N.A. prüfen (bisher nur Tests und ein
      Durchlauf mit nachgebildeten Bild-Ereignissen gegen Deneb)
- [ ] StarBoard (eigenes Repo): denselben Empfang nachziehen (Vorlage `src/Deneb.Plugins.Astro/StarMessenger/`)
- [ ] Astro: mit echten Daten einer Nacht prüfen
- [ ] Kalender: mit echten Google-Kalendern prüfen (bisher nur erfundene). Zu bedenken: Ohne Anmeldung sieht jeder im Heimnetz
      die Termine
- [ ] Kompaktes Layout auf echten Handys prüfen (bisher nachgebildete Fenstergrößen; vor allem iPhone/Safari)
- [ ] Wischen auf dem echten Pi-Display prüfen (bisher mit Maus und nachgebildeten Zeigerereignissen)
- [ ] Verlauf: dritter Tab „Ladestand" mit Kurve aus SQLite-Snapshots (Daten werden schon aufgezeichnet,
      `ITelemetrySnapshotStore.GetSinceAsync`; fehlt: Endpunkt + UI)
- [ ] Benachrichtigungen in SQLite zwischenspeichern, falls die API nur einen begrenzten Zeitraum liefert (noch nicht geprüft)
- [ ] Weitere `chargingStatus`-Werte außer `"none"` und `"charging"` kennenlernen (Unbekanntes → `Unknown`), z. B. angesteckt
      ohne zu laden oder fertig geladen. `"charging"` und `remainingChargeTime` kamen am 26.12.2026 erstmals wirklich
- [ ] Auto: Antwortet es auf die Abfrage auch im Stand (nicht beim Laden), und reichen dafür 60 s?
- [ ] Nachtmodus automatisch nach Uhrzeit / Dämmerung?
- [ ] Einstellungen weiter füllen (Plugins ein/aus, Polling-Intervall, Nachtmodus-Zeiten, Laufleistung `Auto:Mileage`).
      Zugangsdaten sind drin (5.4, 7a), Anzeige-Einstellungen des Frontends auch (7b). Für Werte, die das Backend liest,
      fehlt noch ein unverschlüsselter Speicher als Konfigurationsquelle (wie `ProtectedSettingsProvider`, mit Prüfung je Feld)
- [ ] `deploy/` auf einem echten Pi durchspielen (bisher nur unter Windows gebaut und geprüft: Syntax, linux-arm64-Build,
      Zertifikat-Schutz in den Tests, Kiosk-Start mit Attrappen); danach `systemd-analyze security deneb` ansehen.
      Kiosk prüfen: Zeiger weg, Autologin, kein Blanking, startet labwc die Taskleiste trotzdem, squeekboard in Chromium?
- [ ] Abdunkeln bei Inaktivität am echten Pi prüfen: Weckt die Berührung bei Helligkeit 3, bleibt die Kachel dabei zu? (Der gehärtete
      Dienst darf die Helligkeit dort ändern, geprüft 01.01.2027)
- [ ] Herunterfahren am echten Pi prüfen: meldet `install.sh` bei Schritt 7/8 „erlaubt“, geht der Pi nach dem Knopf wirklich aus?
- [ ] Diashow am echten Pi prüfen: große Fotos (Ladezeit, ruckelfreie Überblendung), Rechte auf `/srv/deneb/bilder`. Sie leuchtet auch
      nachts mit voller Helligkeit – so gewollt
- [ ] Display nachts dimmen (Helligkeit nach Uhrzeit/Nachtmodus, über `DisplayBacklight`)
- [ ] PV: Verhalten von `wr2` nachts prüfen (Datamanager-Karte im Nachtmodus nicht erreichbar? Dann zeigt die Detailansicht
      „nicht erreichbar" – ggf. nachts als „schläft" statt als Fehler darstellen)
- [ ] PV: Ursache der 5–7 % Abweichung zwischen Archiv und eigener Aufzeichnung (Verbrauch, Netz) klären
- [ ] PV: Hausverbrauch-Formel einmal mit Solar.web vergleichen (Annahme: `wr2` speist hinter dem Smart Meter ein)
- [ ] PV: weitere `Battery_Mode`-Werte und Wechselrichter-Statuscodes im Betrieb kennenlernen; Akku-Ladestand als eigene Kurve?
- [ ] Wallbox: mit dem echten Wattpilot prüfen (Anmeldung PBKDF2 oder bcrypt, Werte beim nächsten Laden: `car`, `nrg`,
      `wh`, `lmo`-Namen 4/5). Annahme: Die Wallbox hängt hinter dem Smart Meter (steckt also im Gesamtverbrauch) –
      mit Solar.web vergleichen. Die Schnittstelle ist inoffiziell; ein Firmware-Update kann sie ändern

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
6. ~~Kiosk-/systemd-Dateien unter `deploy/`~~ – erledigt 18.12.2026 (Dienstkonto, Härtung, Schlüsselbund per
   systemd-creds an das Gerät gebunden; Kiosk mit labwc-Autostart, Autologin, ohne Blanking, Zeiger per `KioskMode`).
   Noch auf einem echten Pi zu testen (Abschnitt 8)
7. ~~Astro-Plugin: Oberfläche nach StarBoard~~ – erledigt 18.12.2026 (Demo-Quelle, Kachel mit RMS/HFR und Guiding-Verlauf,
   Detailansicht, Einstellungen; Backend 18 Tests, Frontend 41 Tests; im Browser bei 1920 × 1200 geprüft, inkl. Nachtmodus).
   Datenquelle offen (Abschnitt 8)
8. ~~Astro-Einstellungen im Host speichern~~ – erledigt 23.12.2026 (`PluginPreferencesStore`, Endpunkte `preferences`,
   Hub-Meldung `PluginPreferencesChanged`, `PluginPreferences` in `@deneb/core`; Host 12 neue Tests, Frontend 11 neue;
   im Browser mit zwei Tabs geprüft: Änderung kommt ohne Neuladen an, Speichern bei gestopptem Dienst wird nachgeholt)
9. ~~Auto laden in der PV-Ansicht (Wattpilot) + Restladezeit von Toyota~~ – erledigt 23.12.2026 (Abschnitt 6a „Wallbox“;
   PV-Backend 66 neue Tests inkl. Verbindung gegen eine simulierte Wallbox und Referenzwerten für die Anmeldung, Auto 7,
   Host angepasst; Frontend PV 10 neue, Auto 1; im Browser bei 1920 × 1200 geprüft: Laden, kein Auto, getrennt, Nachtmodus).
   Noch mit der echten Wallbox zu prüfen (Abschnitt 8)
10. ~~Astrosessions blättern~~ – erledigt 23.12.2026 (Trennung im Backend, Endpunkt `detail/{key}`, `dn-astro-session-nav`;
   im Browser bei 1920 × 1200 geprüft, inkl. Vergleich und Nachtmodus)
11. ~~Empfang von StarMessenger in Deneb~~ – erledigt 24.12.2026 (Abschnitt 6b; Backend 18 neue Tests, Frontend 2 neue; mit
   simuliertem Absender geprüft: 100 Bilder, 2 Sessions, StarMessage, Grenzen, Vorschau)
12. ~~Versand im N.I.N.A.-Plugin StarMessenger~~ – gebaut 24.12.2026 (anderes Repo, Abschnitt 6b; 37 neue Tests)
13. ~~PV: durch vergangene Tage blättern~~ – erledigt 25.12.2026 (Abschnitt 6a „Archiv“, 5.3; Backend und Frontend mit Tests;
   mit beiden echten Anlagen bei 1920 × 1200 geprüft, inkl. Zeitumstellung, Tag ohne Hybrid-Daten und Nachtmodus)
14. ~~Übersicht mit Seiten, Kalender-Plugin mit Demo-Terminen~~ – erledigt 25.12.2026 (Abschnitte 5.1, 5.6, 6c; Backend 21 neue
   Tests, Frontend 27 neue; im Browser bei 1920 × 1200 geprüft, inkl. Wischen, Nachtmodus und verkleinertem Fenster).
15. ~~Kalender über geheime iCal-Adressen~~ – erledigt 25.12.2026 (Abschnitte 5.4, 6c, 7a; Backend 28 neue Tests, Frontend 4 neue; im
   Browser bei 1920 × 1200 mit erfundenen Kalendern geprüft: Einrichten, falsche Adresse, Ausfall, verlegter Serientermin, Entfernen).
   Noch mit echten Kalendern zu prüfen (Abschnitt 8)
16. ~~Auto selbst nach dem Ladestand fragen, „Lädt“ in Grün~~ – erledigt 26.12.2026 (Abschnitt 6 „Abfrage beim Fahrzeug“;
   Backend und Frontend mit Tests; Abfrage einmal am echten Auto geprüft, Anzeige bei 1920 × 1200 mit Beispieldaten)
17. ~~PV-Detail: „davon Fahrzeug laden“ im Hausverbrauch~~ – erledigt 26.12.2026 (nur Frontend; bei 1920 × 1200 mit Beispieldaten
   geprüft, mit und ohne Wallbox). Mit der echten Wallbox noch zu prüfen (Abschnitt 8)
18. ~~Kalender-Detail: Woche als Standard, Umschalter Woche/Monat~~ – erledigt 26.12.2026 (Abschnitt 5.6; nur Frontend, 16 neue Tests; im
   Browser bei 1920 × 1200 mit Demo-Terminen geprüft, inkl. Termin über Mitternacht und Nachtmodus)
19. ~~Eigenes Layout für Handys~~ – erledigt 26.12.2026 (Abschnitt 5.7; nur Frontend, 6 neue Tests; alle Ansichten bei 390 × 844, 360 × 740,
   320 × 568, 844 × 390 und 768 × 1024 auf Überstände geprüft; bei 1920 × 1200 Element für Element unverändert zum Stand davor)
20. ~~Abdunkeln bei Inaktivität, Einstellungen „Allgemein“~~ – erledigt 01.01.2027 (Abschnitte 5.4, 7; Host 11 neue Tests, Frontend 14 neue;
   im Browser mit nachgebildeter Helligkeitsdatei geprüft: dunkel nach 60 s, erste Berührung macht nur hell). Am Pi noch zu prüfen (Abschnitt 8)
21. ~~Diashow statt Abdunkeln~~ – erledigt 01.01.2027 (Abschnitte 3, 5.4, 7; Host 15 neue Tests, Frontend 15 neue; im Browser bei 1920 × 1200
   mit Quer-, Hoch-, Panorama-, kleinem, gedrehtem und kaputtem Bild geprüft, Einstellungen auch bei 390 × 844 und im Nachtmodus).
   Am Pi noch zu prüfen (Abschnitt 8)
22. ~~Herunterfahren per Knopf in „Allgemein“~~ – erledigt 01.01.2027 (Abschnitte 5.4, 7; Host 6 neue Tests, Frontend 4 neue; im Browser bei
   1920 × 1200 und 390 × 844 geprüft, ohne wirklich auszuschalten). Am Pi noch zu prüfen (Abschnitt 8)
