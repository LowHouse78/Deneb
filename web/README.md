# Deneb – Frontend

Angular-Workspace für das Kiosk-Display (1920 × 1200, Touch). Überblick, Design-Regeln und Architektur: `../CLAUDE.md`.
Am Pi öffnet der Kiosk `/?kiosk` (`KioskMode` in `@deneb/core`: kein Mauszeiger, kein Kontextmenü, Abdunkeln oder Diashow bei Inaktivität); zum Ausprobieren
im Browser `?kiosk` anhängen, `?kiosk=0` schaltet wieder ab.

| Projekt | Inhalt |
|---|---|
| `projects/shell` | App: Startbildschirm (`/`, Seiten zum Wischen), Detailansicht (`/plugin/:id`), Einstellungen (`/settings`, mit „Allgemein“), Abdunkeln und Diashow im Kiosk (`display/`), Registrierung der Plugins in `app.config.ts` |
| `projects/core` | `@deneb/core`: Datenzugriff (REST + SignalR), Store, Anzeige-Einstellungen im Host (`PluginPreferences`), Formate (Europe/Berlin), UI-Bausteine, `styles/deneb.css` |
| `projects/plugin-auto` | `@deneb/plugin-auto`: Kachel und Detailansicht Toyota C-HR+ |
| `projects/plugin-pv` | `@deneb/plugin-pv`: Kachel und Detailansicht Photovoltaik (Fronius, Auto an der Wallbox), Tageskurve als SVG |
| `projects/plugin-calendar` | `@deneb/plugin-calendar`: Kachel mit dem nächsten Termin, Detailansicht mit Woche oder Monat und Tagesliste |
| `projects/plugin-astro` | `@deneb/plugin-astro`: Astrosession nach StarBoard – Kachel (RMS, HFR, Guiding-Verlauf), Detailansicht mit Diagrammen (`lib/chart/`, `lib/detail/`), Einstellungen (im Host gespeichert, Zeitraum je Gerät) |

Die Libraries werden nicht einzeln gebaut, sondern über die Pfade in `tsconfig.json` direkt in die Shell kompiliert.

## Befehle

```bash
npm ci            # einmalig
npm start         # http://localhost:4200, /api und /hubs gehen an das Backend auf Port 5000
npm test          # Vitest für alle sechs Projekte
npm run build     # Produktions-Build nach ../src/Deneb.Host/wwwroot
```

Die Oberfläche hat eine feste Größe von 1920 × 1200 und scrollt nicht. In anderen Fenstergrößen skaliert die Shell
sie passend (`projects/shell/src/app/stage.ts`); zum Prüfen von Abständen und Schriftgrößen den Viewport auf
1920 × 1200 stellen.

Auf Handys und Tablets hochkant gilt ein kompaktes Layout (Karten untereinander, die Seite scrollt; Regeln in `../CLAUDE.md`,
Abschnitt 5.7). Zum Prüfen den Viewport auf 390 × 844, 844 × 390 und 768 × 1024 stellen. Styles dafür stehen am Ende der
jeweiligen Komponente in `@container stage (max-width: 1700px)` bzw. `(max-width: 1200px)`, nicht in `@media`.

## Visual Studio

`Deneb.Web.esproj` nimmt den Workspace in `../Deneb.slnx` auf: Die Dateien erscheinen im Projektmappen-Explorer, die
npm-Skripte im Kontextmenü des Projekts, und als Startprojekt führt es `npm start` aus. Gebaut und getestet wird weiter
mit den npm-Befehlen oben – `dotnet build` und `dotnet test` rufen bewusst kein npm auf (`ShouldRunNpmInstall` und
`ShouldRunBuildScript` sind aus). Backend und Frontend gemeinsam starten: Projektmappe → Eigenschaften →
Mehrere Startprojekte → `Deneb.Host` und `Deneb.Web`.

## Neues Plugin

1. Backend-Plugin mit eindeutiger Id anlegen (siehe `../CLAUDE.md`).
2. `ng generate library plugin-<name> --prefix dn`, danach wie bei `plugin-auto`: Build-Target in `angular.json`
   entfernen, `test.options.buildTarget` auf `shell:build:development`, Pfad `@deneb/plugin-<name>` in `tsconfig.json`
   auf `./projects/plugin-<name>/src/public-api.ts`.
3. Kachel- und Detail-Komponente mit den Inputs `info` und `data` schreiben, als `DashboardPluginUi` exportieren und in
   `projects/shell/src/app/app.config.ts` bei `provideDashboardPlugins(…)` eintragen. `icon` setzen (wie in der Kachel),
   damit das Plugin in den Einstellungen sein Symbol zeigt.
4. Optional eine Einstellungen-Komponente (Input `info`) als `settings` angeben. Sie erscheint unter `/settings/<id>` im
   Bereich „Plugin-Einstellungen“; Kopfzeile, Plugin-Liste und Status liefert die Shell. Zugangsdaten:
   Backend-Plugin implementiert `IPluginCredentials`, die Komponente bindet `<dn-credentials-form [pluginId]="info().id" />`
   ein (Beispiele: `auto-settings.ts`, `pv-settings.ts`). Reine Anzeige-Einstellungen, die das Backend nicht auswertet:
   `PluginPreferences` aus `@deneb/core` (`watch`, `value`, `save`; gespeichert im Host, gilt auf allen Geräten, Änderungen
   kommen per Hub). Beispiel: `astro-settings.ts` mit `AstroPrefs` in `prefs.ts` – dort auch, wie gespeicherte Werte beim
   Lesen geprüft werden. Nie Zugangsdaten darin ablegen (unverschlüsselt).
