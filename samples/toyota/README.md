# Toyota-API – Beispielantworten

Echte Antworten (HTTP 200) vom 14./15.12.2026. Alle Zeitstempel UTC.

**Achtung:** enthalten echte VIN und Parkposition – nicht in ein öffentliches Repository pushen oder vorher anonymisieren.

| Datei | Endpunkt |
|---|---|
| `vehicle-status.json` | Fahrzeugstatus (Türen, Fenster, Licht) - GET /v1/vehicle/status |
| `v3_telemetry.json` | Telemetrie (Kilometerstand, Tank, Reichweite) - GET /v3/telemetry |
| `v1_location.json` | Standort - GET /v1/location |
| `v1_vehiclehealth_status.json` | Fahrzeugzustand / Warnmeldungen - GET /v1/vehiclehealth/status |
| `v1_vehicle_electric_status.json` | Lade-/Batteriestatus (nur Hybrid/Elektro) - GET /v1/vehicle/electric/status |
| `v1_vehicle_climate-status.json` | Klimatisierung - GET /v1/vehicle/climate-status |
| `v1_servicehistory_vehicle_summary.json` | Service-Historie - GET /v1/servicehistory/vehicle/summary |
| `v2_notification_history.json` | Benachrichtigungen - GET /v2/notification/history |
