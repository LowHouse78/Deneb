# Toyota-API – anonymisierte Testdaten

Anonymisierte Kopien der echten Antworten aus `samples/toyota/` (vom 14./15.12.2026), gleiche Dateinamen.
Verwendet von den Unit-Tests und als Datenquelle für den `FakeToyotaApiClient`, wenn keine echten
Beispieldaten vorliegen.

Ersetzt wurden nur diese Felder, alles andere ist unverändert:

| Feld | Platzhalter |
|---|---|
| `vin`, `placeholders[]`, VIN-Präfix in `message` | `VIN00000000000000` (enthält „I“, ist also nie eine gültige VIN) |
| `vehicleLocation.latitude` / `longitude` | `50.0` / `8.0` |
| `serviceProvider` | `Autohaus Muster GmbH` |
| `serviceHistoryId` | `100000001`, `100000002` |
| `notificationGroupId` | `00000000-0000-4000-8000-0000000000NN` |
| `messageId` | `0000000000000000000000NN` |

Neue Antworten nur anonymisiert hier ablegen. `ToyotaFixturesTests` prüft, dass keine gültige VIN
und keine anderen Koordinaten enthalten sind.
