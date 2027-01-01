# Design-Referenz

Live-Mockups (interaktiv, Nachtmodus umschaltbar): https://claude.ai/artifact/WtuLJJ98UcoqEYonFj7MkH
Ursprung des Looks (StarMessenger-Dashboard, Astro): https://claude.ai/artifact/8iao3oXuX6aCasEued4oQh

| Datei | Inhalt |
|---|---|
| `screenshots/01-startbildschirm.png` | Kachelauswahl (verkleinert dargestellt, Original 1920 × 1200) |
| `screenshots/02-autostatus.png` | Detailansicht Auto mit echten API-Werten |
| `tokens.css` | Farben (Tag/Nacht), Schriften, Maße – Referenz; im Frontend umgesetzt in `web/projects/core/src/styles/deneb.css` |
| `mockups/Main.dc.html` | Quelltext Startbildschirm |
| `mockups/Auto.dc.html` | Quelltext Autostatus |

## Hinweise zu den Mockup-Dateien

Die `.dc.html`-Dateien stammen aus dem Claude-Design-Canvas. Sie sind **keine lauffähigen Seiten**
(Platzhalter `{{…}}`, `<sc-for>`/`<sc-if>`, eigenes Runtime-Script), aber das Markup mit allen
Inline-Styles ist die exakte Vorlage für Abstände, Größen, Farben und Icons (Inline-SVG).
Beim Umsetzen in Angular-Komponenten:

- `<sc-for list="{{x}}" as="y">` → `@for (y of x; track $index)`
- `<sc-if value="{{x}}">` → `@if (x)`
- `{{x}}` → Angular-Binding
- `class="pi {{themeCls}}"` → Nachtmodus über `.night` am Root (siehe `tokens.css`)
- Daten im `renderVals()`-Script sind Beispieldaten aus den echten API-Antworten (`samples/toyota/`).
  Anonymisiert (auch im Screenshot): VIN-Endung `…000000`, Standort `50,00000° N · 8,00000° O`,
  Händler „Autohaus Muster GmbH“. Die übrigen Werte (Ladestand, Reichweite, Meldungen …) sind echt.
- Nicht im Mockup: Karte „Laufleistung“ im Autostatus (zwischen Fahrzeug und Verlauf, 350 px breit, Verlauf entsprechend
  schmaler). Gleicher Kartenstil wie „Fahrzeug“, Balken wie `dn-progress-bar`, ab der Warnschwelle in `--warn`.
- Abweichend vom Mockup: Der Einstellungen-Button zeigt ein Zahnrad mit 8 Zähnen (`dn-icon name="settings"`) statt des
  Kreises mit Strahlen, der zu sehr nach Sonne aussah. Die Einstellungen-Ansicht selbst ist nicht im Mockup (CLAUDE.md 5.4).

## Regeln

- Feste Fläche 1920 × 1200, die Seite scrollt nie – nur der Verlauf-Bereich (`.scroll`); andere Bildschirme zeigen sie skaliert,
  Handys ein eigenes, scrollendes Layout (`CLAUDE.md`, Abschnitt 5.7)
- Schrift ≥ 22 px, Touch-Flächen ≥ 88 px
- Echte `<button>` / `<a>` für alles Antippbare, `aria-label` bei Icon-Buttons
- Icons als Inline-Stroke-SVG (24er viewBox, stroke-width 1.8–2.2), keine Emojis
- Große Zahlen in Space Grotesk 600, Einheiten kleiner in `--muted`
