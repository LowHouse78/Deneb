# Deneb – Frontend

Angular-Workspace für das Kiosk-Display (1920 × 1200, Touch). Überblick, Design-Regeln und Architektur: `../CLAUDE.md`.

| Projekt | Inhalt |
|---|---|
| `projects/shell` | App: Startbildschirm (`/`), Detailansicht (`/plugin/:id`), Registrierung der Plugins in `app.config.ts` |
| `projects/core` | `@deneb/core`: Datenzugriff (REST + SignalR), Store, Formate (Europe/Berlin), UI-Bausteine, `styles/deneb.css` |
| `projects/plugin-auto` | `@deneb/plugin-auto`: Kachel und Detailansicht Toyota C-HR+ |
| `projects/plugin-astro` | `@deneb/plugin-astro`: Gerüst |

Die Libraries werden nicht einzeln gebaut, sondern über die Pfade in `tsconfig.json` direkt in die Shell kompiliert.

## Befehle

```bash
npm ci            # einmalig
npm start         # http://localhost:4200, /api und /hubs gehen an das Backend auf Port 5000
npm test          # Vitest für alle vier Projekte
npm run build     # Produktions-Build nach ../src/Deneb.Host/wwwroot
```

Zum Ansehen im Browser den Viewport auf 1920 × 1200 stellen – die Seite hat eine feste Größe und scrollt nicht.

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
   `projects/shell/src/app/app.config.ts` bei `provideDashboardPlugins(…)` eintragen.
