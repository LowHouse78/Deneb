# Fronius Solar API – anonymisierte Testdaten

Anonymisierte Kopien der echten Antworten aus `samples/fronius/` (17.12.2026, ca. 10:00), gleicher Aufbau:
je Anlage ein Ordner (`hybrid`, `wr2`), darin eine Datei je Endpunkt. Verwendet von den Unit-Tests und als
Datenquelle für den `FakeFroniusClient` im Entwicklungsmodus.

| Anlage | Gerät | Inhalt |
|---|---|---|
| `hybrid` | Hybrid-Wechselrichter mit Datamanager, Smart Meter am Netzanschluss, LG-Chem-Akku (Solar API 1.8-1) | Leistungsfluss, Wechselrichter, Speicher |
| `wr2` | Wechselrichter mit Datamanager-Karte, nur Erzeugung (Solar API 1.5-16) | Leistungsfluss, Wechselrichter – den Speicher-Endpunkt gibt es dort nicht (HTTP 404) |

Ersetzt wurden nur diese Felder, alles andere ist unverändert:

| Feld | Platzhalter |
|---|---|
| `Serial` (Zähler, Speicher) | `00000000` |
| `UniqueID` (Wechselrichter) | `000000` |
| `CustomName` (Anlagenname) | `Wechselrichter` |

`GetArchiveData.json` ist **erfunden** (Aufbau wie die echten Antworten, Werte berechnet): Ein echter Tag würde zeigen, wann
jemand zu Hause ist. Dort stehen die Seriennummern in den Schlüsseln (`meter:00000000`, `storage:00000000`). Der
`FakeFroniusClient` liefert die Datei für jeden Tag.

Neue Antworten nur anonymisiert hier ablegen. `FroniusFixturesTests` prüft, dass nur diese Platzhalter vorkommen.
