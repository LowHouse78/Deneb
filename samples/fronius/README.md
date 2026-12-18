# Fronius – echte Antworten (vertraulich)

Echte Antworten der lokalen Fronius Solar API v1 beider Datamanager im Heimnetz, je Anlage ein Ordner
(`hybrid` = 192.168.2.181, `wr2` = 192.168.2.180), je Endpunkt eine Datei:

| Datei | Endpunkt |
|---|---|
| `GetPowerFlowRealtimeData.json` | `/solar_api/v1/GetPowerFlowRealtimeData.fcgi` |
| `GetInverterInfo.json` | `/solar_api/v1/GetInverterInfo.cgi` |
| `GetStorageRealtimeData.json` | `/solar_api/v1/GetStorageRealtimeData.cgi?Scope=System` (nur `hybrid`; `wr2` antwortet mit 404) |

Die JSON-Dateien enthalten Seriennummern und den Anlagennamen und sind per `.gitignore` ausgeschlossen.
Anonymisierte Kopien für Tests und Entwicklung: `tests/Deneb.Plugins.Pv.Tests/Fixtures/fronius/`.

Neu abrufen (PowerShell, im Projektordner):

```powershell
foreach ($s in @(@{Id='hybrid'; Ip='192.168.2.181'}, @{Id='wr2'; Ip='192.168.2.180'})) {
  foreach ($e in 'GetPowerFlowRealtimeData.fcgi', 'GetInverterInfo.cgi', 'GetStorageRealtimeData.cgi?Scope=System') {
    $name = $e.Split('.')[0]
    Invoke-WebRequest "http://$($s.Ip)/solar_api/v1/$e" -OutFile "samples/fronius/$($s.Id)/$name.json"
  }
}
```

Mit `"Fronius": { "Mode": "Fake", "FakeDataPath": "../../samples/fronius" }` liest der Host diese Dateien statt der Geräte.
