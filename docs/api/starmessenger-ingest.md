# Empfang von StarMessenger („Send Data to StarBoard“), Protokoll 1

Vertrag zwischen dem N.I.N.A.-Plugin **StarMessenger** (sendet) und einem Dashboard (empfängt). Umgesetzt in Deneb
(`src/Deneb.Plugins.Astro/StarMessenger/`); **StarBoard** soll später dieselben Pfade anbieten. Im Plugin stehen deshalb
nur Adresse (`http://<Host>:<Port>`) und Schlüssel, nichts Deneb-spezifisches.

## Grundregeln

- Alle Anfragen mit `Authorization: Bearer <Schlüssel>`. Der Schlüssel entsteht im Dashboard (Deneb: Einstellungen →
  Astrosession) und wird genau einmal angezeigt. Groß-/Kleinschreibung, Bindestriche und Leerzeichen sind egal.
- JSON in camelCase, UTF-8, höchstens 64 KiB. Unbekannte Felder werden ignoriert, fehlende Messwerte sind `null` oder fehlen.
- Zeiten ISO 8601 **mit** `Z` oder Offset; ohne Offset 400. Zahlen in invarianter Kultur, kein `NaN`.
- Jedes Bild und jede StarMessage bekommt im Plugin **einmalig eine GUID**, die in den Zwischenspeicher geschrieben wird.
  `PUT` mit derselben GUID ersetzt den Eintrag, Wiederholen ist also immer gefahrlos. Die N.I.N.A.-Bildnummer eignet sich
  nicht als Kennung.
- Die Reihenfolge ist egal: Eine StarMessage darf vor ihrem Bild ankommen. Nur die Vorschau braucht ihr Bild.
- **Nicht senden:** Dateipfade (enthalten den Windows-Benutzernamen) und den Standort der Sternwarte.

## Endpunkte (`/api/starmessenger/v1`)

| Methode | Pfad | Inhalt | Erfolg |
|---|---|---|---|
| GET | `/status` | – („Verbindung testen“) | 200 `{ "service": "Deneb", "protocolVersion": 1 }` |
| PUT | `/images/{guid}` | Werte eines gespeicherten **Light-Frames** | 201 neu, 200 ersetzt |
| PUT | `/images/{guid}/preview` | `image/jpeg` oder `image/png`, höchstens 512 KiB (Empfehlung: 400 px breit) | 204 |
| PUT | `/messages/{guid}` | gesendete oder fehlgeschlagene StarMessage | 201 neu, 200 ersetzt |
| PUT | `/conditions` | **alle** derzeit aktiven Bedingungen, ersetzt die vorigen | 204 |

### Bild

```json
{
  "exposureStart": "2026-12-17T21:30:00Z",
  "exposureEnd": "2026-12-17T21:32:00Z",
  "targetName": "M 33", "targetRa": "01:33:50", "targetDec": "30° 39' 36\"",
  "filter": "L", "duration": 120,
  "hfr": 2.1, "stars": 1500,
  "rmsTotal": 0.5, "rmsRa": 0.35, "rmsDec": 0.36,
  "mean": 1400, "median": 1350, "min": 800, "max": 65535, "stdDev": 130, "mad": 75,
  "temperature": 4.2, "skyQuality": 20.9, "bortle": 4,
  "focuserPosition": 12400, "rotatorPosition": 87.5, "rotatorMechPosition": 92.2
}
```

Pflicht sind nur `exposureStart` und `exposureEnd`. `targetName` ist der reine Name **ohne** Koordinaten: Ein anderer Name
beginnt eine neue Session. RMS in ″, Belichtung in s, Temperatur in °C, Himmelsqualität in mag/″², Rotator in Grad;
`stars`, `bortle` und `focuserPosition` sind ganze Zahlen.

### StarMessage

```json
{
  "sentAt": "2026-12-17T21:32:05Z",
  "imageId": "7f0c9f3e-3c0b-4b57-9f0e-5b7f3a1d2c44",
  "triggerKind": "condition",
  "title": "RMS Total > 1",
  "channels": ["pushover"], "success": true,
  "conditions": [
    { "parameter": "RMSTotal", "operator": ">", "value": "1.0", "consecutiveCount": 3 }
  ]
}
```

Pflicht: `sentAt`, `triggerKind` (`exposures` | `condition` | `instruction`), `title`. `channels`: `pushover`, `ntfy`, `email`.
`conditions` enthält nur die **erfüllten** Bedingungen; `parameter` ist der Name aus den StarMessenger-Einstellungen.
`detail` (optional) ist freier Zusatztext.

**Messwerte gehören nur ins Bild**, nie in die StarMessage: Sie werden genau einmal übertragen und gespeichert. Den Wert, der
eine Bedingung ausgelöst hat, liest das Dashboard über `imageId` aus den Messwerten des Bildes. Mit der Vorschau hat das nichts
zu tun. Kommt das Bild erst nach der StarMessage an, fehlt der Wert nur bis dahin.

### Bedingungen

```json
{ "conditions": [ { "parameter": "HFR", "operator": ">", "value": "3.0", "consecutiveCount": 1, "channel": "pushover" } ] }
```

Daraus entstehen die Grenzlinien: `HFR >`, `RMSTotal >` (kleinster Wert gilt) und `Stars <` (größter Wert gilt).
Senden beim Start einer Sequenz und wenn sich eine Bedingung ändert. **StarMessenger 2.0.0 sendet sie nicht** (der Versand
ist bewusst vom Sequencer getrennt); die Grenzlinien stellt man im Dashboard ein.

## Fehler und Wiederholen

| Antwort | Bedeutung | Was das Plugin tut |
|---|---|---|
| 400, 413, 415 | Inhalt ungültig, zu groß oder falscher Typ | verwerfen und protokollieren, Wiederholen hilft nicht |
| 401 | Schlüssel fehlt oder falsch | behalten, dem Benutzer melden, später erneut |
| 404 bei `/preview` | Bild noch nicht bekannt | erst das Bild senden |
| 503 | Empfang nicht eingerichtet | behalten, später erneut |
| andere 5xx, keine Verbindung | Dashboard nicht erreichbar | behalten, mit wachsendem Abstand erneut |

Das Dashboard bewahrt nur die Vorschau des letzten Bildes jeder Session auf. Beim Nachsenden genügt daher die neueste.
