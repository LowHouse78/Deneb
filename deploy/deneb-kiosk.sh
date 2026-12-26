#!/usr/bin/env bash
# Deneb im Chromium-Kiosk – wird von kiosk-install.sh als /usr/local/bin/deneb-kiosk installiert und aus
# ~/.config/labwc/autostart des Kiosk-Benutzers gestartet (als dieser Benutzer, nicht als root).
#
#  - wartet, bis der Dienst antwortet (sonst bliebe Chromium auf einer Fehlerseite stehen)
#  - startet Chromium im Vollbild mit eigenem Profil und /?kiosk (kein Mauszeiger, kein Kontextmenü)
#  - startet Chromium nach einem Absturz neu
#
# Beenden (z. B. per SSH): pkill -f deneb-kiosk; pkill chromium
# Chromium-Ausgaben: $XDG_RUNTIME_DIR/deneb-kiosk.log (im Arbeitsspeicher, bei jedem Start neu)
set -u

URL=${DENEB_URL:-http://localhost:5000}
PROFILE=${XDG_CONFIG_HOME:-$HOME/.config}/deneb-kiosk
LOG=${XDG_RUNTIME_DIR:-/tmp}/deneb-kiosk.log

browser=$(command -v chromium || command -v chromium-browser) || {
  echo "deneb-kiosk: Chromium fehlt (sudo apt install chromium)" >&2
  exit 1
}

# Höchstens 5 Minuten auf den Dienst warten (Start nach dem Booten dauert auf dem Pi einige Sekunden).
for _ in $(seq 150); do
  if curl -fsS -o /dev/null --max-time 2 "$URL/api/plugins"; then
    break
  fi
  sleep 2
done

while true; do
  # Nach Stromausfall nicht „Chromium wurde nicht ordnungsgemäß beendet“ anzeigen.
  preferences=$PROFILE/Default/Preferences
  if [[ -f $preferences ]]; then
    sed -i 's/"exited_cleanly":false/"exited_cleanly":true/; s/"exit_type":"[^"]*"/"exit_type":"Normal"/' "$preferences"
  fi

  # --password-store=basic: keine Abfrage zum Entsperren des Schlüsselbunds beim Start
  # --overscroll-history-navigation=0 / --disable-pinch: kein Zurück per Wischen, kein Zoomen mit zwei Fingern
  "$browser" "$URL/?kiosk" \
    --kiosk \
    --noerrdialogs \
    --disable-infobars \
    --no-first-run \
    --user-data-dir="$PROFILE" \
    --password-store=basic \
    --ozone-platform=wayland \
    --overscroll-history-navigation=0 \
    --disable-pinch \
    --disable-features=Translate \
    --check-for-update-interval=31536000 \
    >"$LOG" 2>&1
  sleep 3
done
