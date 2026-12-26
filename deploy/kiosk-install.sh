#!/usr/bin/env bash
# Richtet den Kiosk ein: Nach dem Booten meldet sich der Desktop-Benutzer automatisch an, und Chromium zeigt Deneb
# im Vollbild. Voraussetzung: Raspberry Pi OS mit Desktop (labwc) und der Dienst aus install.sh.
#
# Aufruf als der Benutzer, der am Display angemeldet sein soll:  sudo bash kiosk-install.sh
# Für einen anderen Benutzer:                                    sudo bash kiosk-install.sh <benutzer>
#
#  1. /usr/local/bin/deneb-kiosk (Start von Chromium, siehe deneb-kiosk.sh)
#  2. Eintrag in ~/.config/labwc/autostart des Benutzers
#  3. raspi-config: automatische Anmeldung am Desktop, Bildschirm nie abschalten
set -euo pipefail

SRC=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
LINE='/usr/local/bin/deneb-kiosk &'

fail() {
  echo "Fehler: $*" >&2
  exit 1
}

[[ $EUID -eq 0 ]] || fail "bitte mit sudo aufrufen: sudo bash $0"
user=${1:-${SUDO_USER:-}}
[[ -n $user && $user != root ]] || fail "Benutzer angeben: sudo bash $0 <benutzer>"
[[ $user != deneb ]] || fail "nicht das Dienstkonto deneb, sondern den Desktop-Benutzer angeben"
id "$user" &>/dev/null || fail "Benutzer $user gibt es nicht"
home=$(getent passwd "$user" | cut -d: -f6)
[[ -f $SRC/deneb-kiosk.sh ]] || fail "deneb-kiosk.sh fehlt neben kiosk-install.sh"
command -v labwc >/dev/null || fail "labwc fehlt – Raspberry Pi OS mit Desktop (Wayland, labwc) verwenden"
command -v chromium >/dev/null || command -v chromium-browser >/dev/null || fail "Chromium fehlt: sudo apt install chromium"
command -v curl >/dev/null || fail "curl fehlt: sudo apt install curl"
systemctl is-enabled --quiet deneb.service 2>/dev/null || echo "Hinweis: Dienst deneb ist nicht eingerichtet – vorher install.sh aufrufen."

echo "1/3 Startskript /usr/local/bin/deneb-kiosk"
install -m 755 -o root -g root "$SRC/deneb-kiosk.sh" /usr/local/bin/deneb-kiosk

echo "2/3 Autostart für $user"
autostart=$home/.config/labwc/autostart
sudo -u "$user" mkdir -p "$(dirname "$autostart")"
if [[ -f $autostart ]] && grep -qxF "$LINE" "$autostart"; then
  echo "    bereits eingetragen"
else
  if [[ -f $autostart && ! -f $autostart.vor-deneb ]]; then
    cp -p "$autostart" "$autostart.vor-deneb"
  fi
  if [[ -s $autostart && -n $(tail -c 1 "$autostart") ]]; then
    printf '\n' | sudo -u "$user" tee -a "$autostart" >/dev/null # letzte Zeile ohne Zeilenende
  fi
  printf '%s\n' "$LINE" | sudo -u "$user" tee -a "$autostart" >/dev/null
  echo "    $autostart: $LINE"
fi

echo "3/3 Automatische Anmeldung, Bildschirm bleibt an"
if command -v raspi-config >/dev/null; then
  # raspi-config richtet die Anmeldung für SUDO_USER ein
  SUDO_USER=$user raspi-config nonint do_boot_behaviour B4 # Desktop mit automatischer Anmeldung
  raspi-config nonint do_blanking 1                         # 1 = Bildschirm nicht abschalten
else
  echo "    raspi-config fehlt: automatische Anmeldung und Bildschirmschoner bitte selbst einstellen"
fi

echo
echo "Fertig. Nach einem Neustart (sudo reboot) zeigt das Display Deneb im Vollbild."
