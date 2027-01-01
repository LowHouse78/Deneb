# Deneb auf dem Raspberry Pi

Installation als systemd-Dienst mit eigenem Dienstkonto. Gespeicherte Zugangsdaten sind verschlüsselt, und der
Schlüssel dazu ist an das Gerät gebunden. Voraussetzung: Raspberry Pi OS **64-bit**, Bookworm oder neuer (systemd ≥ 250).

| Datei | Zweck |
|---|---|
| `publish.ps1` | Windows: baut Angular und den Host (`linux-arm64`, self-contained) nach `artifacts\deploy\deneb` |
| `install.sh` | Pi: installiert bzw. aktualisiert alles, beliebig oft aufrufbar |
| `deneb.service` | systemd-Dienst (Pfade, Zertifikat, Härtung) |
| `99-deneb-backlight.rules` | udev-Regel: Der Dienst darf die Helligkeit des Displays ändern |
| `50-deneb-poweroff.rules` | polkit-Regel: Der Dienst darf das Gerät herunterfahren |
| `deneb.env.example` | Vorlage für `/etc/deneb/deneb.env` (eigene Werte, alles auskommentiert) |
| `kiosk-install.sh` | Pi: Kiosk am Display einrichten (einmalig) |
| `deneb-kiosk.sh` | Start von Chromium im Vollbild, wird als `/usr/local/bin/deneb-kiosk` installiert |

## Installieren und aktualisieren

Im Repo unter Windows:

```powershell
.\deploy\publish.ps1
scp -r artifacts\deploy\deneb <benutzer>@<pi>:~/
ssh -t <benutzer>@<pi> "sudo bash ~/deneb/install.sh"
ssh -t <benutzer>@<pi> "sudo bash ~/deneb/kiosk-install.sh"   # nur beim ersten Mal, dann: sudo reboot
```

Bei einem Update bleiben Verlauf, gespeicherte Zugangsdaten und Zertifikat erhalten. `-SkipFrontend` nimmt das
vorhandene `wwwroot`, statt Angular neu zu bauen. `kiosk-install.sh` muss bei einem Update nicht erneut laufen.

**Zugangsdaten eingeben:** Am sichersten vom PC aus über einen SSH-Tunnel. Dann läuft nichts unverschlüsselt durchs
Heimnetz, und die Einstellungen zeigen keinen HTTP-Hinweis:

```powershell
ssh -L 5000:localhost:5000 <benutzer>@<pi>
```

Solange die Verbindung offen ist, am PC `http://localhost:5000/settings` öffnen. Alternativ direkt am Pi oder per VPN.
Ob die Bildschirmtastatur (squeekboard) im Kiosk zuverlässig erscheint, ist ungeprüft.

## Was install.sh einrichtet

| Ort | Inhalt | Rechte |
|---|---|---|
| Konto `deneb` | Systemkonto ohne Login (`nologin`), nur für den Dienst | – |
| `/opt/deneb` | Programm mit .NET-Laufzeit und `wwwroot` | root, für den Dienst nur lesbar |
| `/var/lib/deneb` | `auto.db`, `pv.db`, `astro.db`, `settings.dat` (Zugangsdaten), `keys/` (Schlüsselbund), `preferences.json` (Anzeige-Einstellungen, unverschlüsselt) | `deneb`, 700 / Dateien 600 |
| `/etc/deneb/deneb-keys.pem.cred` | Zertifikat für den Schlüsselbund, mit systemd-creds verschlüsselt | root, 600 |
| `/etc/deneb/deneb.env` | eigene Werte (z. B. `Urls`, Fronius-Adressen); wird nie überschrieben | root, 600 |
| `/etc/systemd/system/deneb.service` | Dienst, startet beim Booten, Neustart nach Absturz | root, 644 |
| `/srv/deneb/bilder` | Bilder der Diashow; bleibt bei jedem Update | Benutzer, der installiert; Gruppe `deneb` liest (2750) |
| `/etc/udev/rules.d/99-deneb-backlight.rules` | Gruppe `video` (auch der Dienst) darf die Display-Helligkeit ändern | root, 644 |
| `/etc/polkit-1/rules.d/50-deneb-poweroff.rules` | Konto `deneb` darf ausschalten, sonst nichts (kein Neustart) | root, 644 |

## Kiosk am Display

`kiosk-install.sh` als Desktop-Benutzer mit sudo aufrufen (ein anderer Benutzer als Argument). Es richtet ein:

1. `/usr/local/bin/deneb-kiosk` und eine Zeile `/usr/local/bin/deneb-kiosk &` in `~/.config/labwc/autostart` des
   Benutzers. Eine vorhandene Datei wird vorher einmal als `autostart.vor-deneb` gesichert.
2. Über raspi-config die automatische Anmeldung am Desktop (`do_boot_behaviour B4`). Der Bildschirm schaltet nie ab
   (`do_blanking 1`).

Nach dem Anmelden wartet `deneb-kiosk`, bis der Dienst antwortet (höchstens 5 Minuten), und startet Chromium im
Vollbild. Nach einem Absturz startet es Chromium neu. Chromium bekommt ein eigenes Profil (`~/.config/deneb-kiosk`),
also bleiben Nachtmodus und Kiosk-Einstellung erhalten. Nach einem Stromausfall erscheint keine
Wiederherstellen-Leiste. Wischen zurück, Zoomen mit zwei Fingern und die Übersetzungsabfrage sind aus.

Den **Mauszeiger** blendet die App aus: Chromium öffnet `/?kiosk`, die App merkt sich das im Profil und setzt
`cursor: none`. labwc kann den Zeiger zwar verstecken (`HideCursor`), aber jede Berührung brächte ihn zurück, weil
Raspberry Pi OS Touch als Maus weitergibt. Außerdem unterdrückt die App im Kiosk das Kontextmenü bei langem Drücken
(außer in Eingabefeldern). `?kiosk=0` schaltet das in einem Browser wieder ab.

Liest labwc nur die eigene `autostart`-Datei des Benutzers (Standard ohne `--merge-config`), starten Taskleiste und
Desktop nicht mehr. Im Kiosk ist das gewollt. Sonst laufen sie im Hintergrund, und Chromium liegt im Vollbild darüber.

**Abdunkeln bei Inaktivität:** Nach 5 Minuten ohne Berührung (Einstellungen → Allgemein) setzt der Dienst die Helligkeit auf 3
(`Display__DimLevel` in `deneb.env`). Die erste Berührung macht nur wieder hell. Dunkelt das Display nicht ab, prüfen:

```bash
ls -l /sys/class/backlight/*/brightness       # Gruppe video, Rechte -rw-rw-r--
curl -s http://localhost:5000/api/display     # {"available":true}
```

**Diashow statt Abdunkeln:** unter Einstellungen → Allgemein einschalten. Bilder (JPG, PNG, WebP, AVIF, GIF, BMP; auch Unterordner)
vom PC aus kopieren; neue erscheinen ohne Neustart, spätestens in der nächsten Runde:

```powershell
scp -r "C:\Pfad\zu\den\Bildern\*" <benutzer>@<pi>:/srv/deneb/bilder/
```

HEIC-Fotos vom iPhone kann Chromium nicht anzeigen, vorher in JPG umwandeln. Die Bilder zeigt nur der Kiosk am Pi, andere Geräte im
Heimnetz können sie nicht abrufen. Anderer Ordner: `Slideshow__Path` in `deneb.env` (nicht unter `/home`).

**Herunterfahren:** Einstellungen → Allgemein → Herunterfahren, nur am Display des Pi. Den Strom erst trennen, wenn die LED nicht mehr grün
leuchtet oder blinkt. Abschalten lässt sich der Knopf mit `Power__AllowPowerOff=false` in `deneb.env`. Klappt es nicht:

```bash
journalctl -u deneb -n 20                     # Grund der Ablehnung
sudo runuser -u deneb -- busctl call org.freedesktop.login1 /org/freedesktop/login1 org.freedesktop.login1.Manager CanPowerOff   # s "yes"
```

- **Kiosk beenden** (per SSH): `pkill -f deneb-kiosk; pkill chromium`. Nach dem nächsten Anmelden startet er wieder.
- **Chromium-Ausgaben:** `/run/user/<uid>/deneb-kiosk.log`, im Arbeitsspeicher und bei jedem Start neu.
- **Kiosk entfernen:** die Zeile aus `~/.config/labwc/autostart` löschen (oder `autostart.vor-deneb` zurückkopieren),
  `sudo rm /usr/local/bin/deneb-kiosk`, Anmeldung wieder per `sudo raspi-config nonint do_boot_behaviour B3`.

## So sind die Zugangsdaten geschützt

1. Der Host verschlüsselt die Werte mit ASP.NET Core Data Protection (AES-256) in `settings.dat`.
2. Die Schlüssel dazu (`keys/`) verschlüsselt er mit einem RSA-Zertifikat (`Settings:KeyCertificatePath`).
3. Das Zertifikat erzeugt `install.sh` einmalig. Der private Schlüssel entsteht in `/run`, also nur im Arbeitsspeicher.
   `systemd-creds encrypt` verschlüsselt es mit dem Geräteschlüssel `/var/lib/systemd/credential.secret`, den nur root
   lesen kann (der Pi hat kein TPM).
4. Beim Start entschlüsselt systemd das Zertifikat (`LoadCredentialEncrypted=`) nach `/run/credentials/deneb.service/`.
   Dort liegt es nur im Arbeitsspeicher und nur für den Dienst lesbar. Fehlt es, startet der Dienst nicht. Er legt nie
   unverschlüsselte Schlüssel an.

| Angriff | geschützt? |
|---|---|
| andere Benutzer und Programme auf dem Pi, auch der Kiosk-Browser | ja: Ordner 700, eigenes Konto |
| Backup oder Kopie von `/var/lib/deneb` und `/etc/deneb` | ja: ohne Geräteschlüssel wertlos |
| Mitlesen im Heimnetz | nur bei Eingabe am Pi oder per VPN (HTTP ist unverschlüsselt) |
| fremde Webseiten im Browser | ja: `PUT` nur mit JSON, Werte werden nie ausgeliefert |
| root auf dem Pi, vollständige Kopie der SD-Karte | **nein**: dafür bräuchte es einen Schlüssel außerhalb der Karte |

Wer die SD-Karte komplett schützen will, könnte die Verschlüsselung an den gerätefesten OTP-Schlüssel von Pi 4/5
binden (`rpi-otp-private-key`). Das ist nicht umgesetzt: Das Einbrennen lässt sich nicht rückgängig machen, und nach einem
Board-Tausch müssten die Zugangsdaten neu eingegeben werden.

## Betrieb

- **Protokoll:** `journalctl -u deneb -f`. Zugangsdaten stehen nie im Protokoll, nur die Namen der geänderten Felder.
- **Neu starten**, etwa nach einer Änderung an `/etc/deneb/deneb.env`: `sudo systemctl restart deneb`
- **Härtung prüfen:** `systemd-analyze security deneb`
- **Neues Gerät oder neues Zertifikat:** Die gespeicherten Zugangsdaten sind dann nicht mehr lesbar. Der Dienst startet
  ohne sie, legt die alte Datei beim nächsten Speichern als `settings.dat.unreadable` ab, und man gibt die Werte neu ein.
  Das ist gewollt: Ein Backup lässt sich nicht auf einem anderen Gerät öffnen.
- **Anzeige-Einstellungen** (z. B. Grenzlinien und Bereiche der Astrosession) stehen unverschlüsselt in
  `/var/lib/deneb/preferences.json` und hängen nicht am Geräteschlüssel: Sie überstehen einen Gerätewechsel, wenn man die
  Datei mitnimmt. Zugangsdaten stehen dort nie. Ist die Datei unlesbar, startet der Dienst mit den Standardwerten und legt
  sie beim nächsten Speichern als `preferences.json.unreadable` ab.
- **Warnung „… Schlüssel … liegen unverschlüsselt“:** Der Host lief schon einmal ohne Zertifikat. Dann
  `sudo systemctl stop deneb`, `/var/lib/deneb/keys` und `/var/lib/deneb/settings.dat` löschen, Dienst starten und die
  Zugangsdaten neu eingeben.
- **Dienst startet nicht, Status `243/CREDENTIALS`:** systemd kann das Zertifikat nicht entschlüsseln, etwa weil
  `/var/lib/systemd/credential.secret` neu erzeugt wurde. Dann `/etc/deneb/deneb-keys.pem.cred` löschen, `install.sh`
  erneut aufrufen und die Zugangsdaten neu eingeben.

## Entfernen

Löscht alles, auch Verlauf und Zugangsdaten:

```bash
sudo systemctl disable --now deneb
sudo rm -rf /opt/deneb /var/lib/deneb /etc/deneb /etc/systemd/system/deneb.service /etc/udev/rules.d/99-deneb-backlight.rules
sudo rm -f /etc/polkit-1/rules.d/50-deneb-poweroff.rules
sudo systemctl daemon-reload
sudo userdel deneb
```

Die Bilder der Diashow bleiben liegen: `/srv/deneb` bei Bedarf selbst löschen. Den Kiosk danach entfernen wie oben beschrieben.
