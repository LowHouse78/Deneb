# Wattpilot-Fixtures (erfunden)

Nachrichten, wie sie ein Fronius Wattpilot über seine lokale WebSocket-Schnittstelle schickt (`hello`, `fullStatus`),
mit **erfundenen** Werten: Seriennummer `00000000`, kein Gerätename, keine Netzwerkdaten. Gelesen von
`FakeWattpilotSource` (`Wattpilot:Mode = Fake`) in den Tests und im Entwicklungsmodus.

Stand passend zu den Fronius-Fixtures (Hausverbrauch 500 W, wenig Überschuss): Fahrzeug angesteckt (`car` 3), Modus
Eco (`lmo` 4), lädt gerade nicht, seit dem Anstecken 8,4 kWh (`wh`), Zählerstand 412,3 kWh (`eto`).

`nrg`: Spannung L1–L3, N (V) · Strom L1–L3 (A) · Leistung L1–L3, N, gesamt (W) · Leistungsfaktor L1–L3, N.
Echte Antworten der eigenen Wallbox nie hier ablegen (Seriennummer!).
