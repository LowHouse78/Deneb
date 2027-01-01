#!/usr/bin/env bash
# Installiert oder aktualisiert Deneb auf dem Raspberry Pi (Raspberry Pi OS 64-bit, Bookworm oder neuer).
# Aufruf im Ordner, den deploy/publish.ps1 erzeugt (app/ + diese Dateien):  sudo bash install.sh
#
#  1. Dienstkonto „deneb“ ohne Anmeldung
#  2. Programm nach /opt/deneb (gehört root, für den Dienst nur lesbar)
#  3. Zertifikat für den Schlüsselbund, mit systemd-creds an dieses Gerät gebunden – nur beim ersten Mal
#  4. /etc/deneb/deneb.env aus der Vorlage – nur beim ersten Mal
#  5. udev-Regel: Der Dienst darf die Helligkeit des Displays ändern (Abdunkeln bei Inaktivität)
#  6. Ordner /srv/deneb/bilder für die Bilder der Diashow – nur beim ersten Mal
#  7. polkit-Regel: Der Dienst darf das Gerät herunterfahren (Knopf in den Einstellungen)
#  8. systemd-Dienst deneb.service einrichten und (neu) starten
#
# Daten bleiben bei einem Update erhalten (/var/lib/deneb: Verlauf, gespeicherte Zugangsdaten, Schlüsselbund).
set -euo pipefail

APP_DIR=/opt/deneb
CONF_DIR=/etc/deneb
PHOTO_DIR=/srv/deneb/bilder # wie Slideshow__Path in deneb.service
CREDENTIAL_NAME=deneb-keys.pem
CREDENTIAL=$CONF_DIR/$CREDENTIAL_NAME.cred
SRC=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

fail() {
  echo "Fehler: $*" >&2
  exit 1
}

[[ $EUID -eq 0 ]] || fail "bitte mit sudo aufrufen: sudo bash $0"
[[ $(uname -m) == aarch64 ]] || fail "nur für 64-bit Raspberry Pi OS (aarch64), dieses System: $(uname -m)"
[[ -f $SRC/app/Deneb.Host && -f $SRC/deneb.service && -f $SRC/99-deneb-backlight.rules && -f $SRC/50-deneb-poweroff.rules ]] ||
  fail "app/Deneb.Host, deneb.service, 99-deneb-backlight.rules oder 50-deneb-poweroff.rules fehlt neben install.sh"
systemd_version=$(systemctl --version | awk 'NR == 1 { print $2 }')
((systemd_version >= 250)) || fail "systemd $systemd_version ist zu alt (mindestens 250 für LoadCredentialEncrypted und %d)"
command -v openssl >/dev/null || fail "openssl fehlt: sudo apt install openssl"

echo "1/8 Dienstkonto deneb"
if ! id deneb &>/dev/null; then
  useradd --system --user-group --home-dir /var/lib/deneb --no-create-home --shell /usr/sbin/nologin deneb
fi

echo "2/8 Programm nach $APP_DIR"
systemctl stop deneb.service 2>/dev/null || true
rm -rf "$APP_DIR.new" "$APP_DIR.old"
cp -r "$SRC/app" "$APP_DIR.new"
chown -R root:root "$APP_DIR.new"
chmod -R u=rwX,go=rX "$APP_DIR.new"
chmod 755 "$APP_DIR.new/Deneb.Host" # von Windows kopiert fehlt das Ausführungsrecht
if [[ -f $APP_DIR.new/createdump ]]; then
  chmod 755 "$APP_DIR.new/createdump"
fi
if [[ -d $APP_DIR ]]; then
  mv "$APP_DIR" "$APP_DIR.old"
fi
mv "$APP_DIR.new" "$APP_DIR"
rm -rf "$APP_DIR.old"

echo "3/8 Zertifikat für den Schlüsselbund"
install -d -m 700 -o root -g root "$CONF_DIR"
if [[ -f $CREDENTIAL ]]; then
  echo "    vorhanden, bleibt (ein neues machte die gespeicherten Zugangsdaten unlesbar)"
else
  # /run liegt im Arbeitsspeicher: Der private Schlüssel landet nie unverschlüsselt auf der SD-Karte.
  tmp=$(mktemp -d /run/deneb-install.XXXXXX)
  trap 'rm -rf "$tmp"' EXIT
  (
    umask 077
    if ! log=$(openssl req -x509 -newkey rsa:3072 -nodes -days 36500 -subj "/CN=Deneb Data Protection" \
      -keyout "$tmp/key.pem" -out "$tmp/cert.pem" 2>&1); then
      echo "$log" >&2
      exit 1
    fi
    # Ohne TPM (Raspberry Pi) verschlüsselt systemd-creds mit /var/lib/systemd/credential.secret (nur root).
    cat "$tmp/cert.pem" "$tmp/key.pem" | systemd-creds encrypt --name="$CREDENTIAL_NAME" - "$CREDENTIAL"
  ) || fail "Zertifikat konnte nicht angelegt werden"
  rm -rf "$tmp"
  chmod 600 "$CREDENTIAL"
  # Probe: lässt sich entschlüsseln und enthält ein Zertifikat (nur über eine Pipe, nichts auf der Karte)
  systemd-creds decrypt --name="$CREDENTIAL_NAME" "$CREDENTIAL" - | openssl x509 -noout >/dev/null ||
    fail "Zertifikat lässt sich nicht entschlüsseln"
  echo "    angelegt: $CREDENTIAL – nur auf diesem Gerät entschlüsselbar"
fi

echo "4/8 Eigene Werte"
if [[ -f $CONF_DIR/deneb.env ]]; then
  echo "    $CONF_DIR/deneb.env vorhanden, bleibt"
else
  install -m 600 -o root -g root "$SRC/deneb.env.example" "$CONF_DIR/deneb.env"
  echo "    $CONF_DIR/deneb.env angelegt (alles auskommentiert)"
fi

echo "5/8 Helligkeit des Displays"
install -m 644 -o root -g root "$SRC/99-deneb-backlight.rules" /etc/udev/rules.d/99-deneb-backlight.rules
# Gilt ab dem nächsten Booten von selbst, hier auch für das schon vorhandene Display. Ohne Display ist das kein Fehler.
udevadm control --reload || true
udevadm trigger --subsystem-match=backlight || true
udevadm settle --timeout=10 || true
if compgen -G "/sys/class/backlight/*/brightness" >/dev/null; then
  echo "    regelbar: $(ls /sys/class/backlight)"
else
  echo "    kein Display mit regelbarer Helligkeit gefunden – Abdunkeln bleibt ohne Wirkung"
fi

echo "6/8 Bilder für die Diashow"
if [[ -d $PHOTO_DIR ]]; then
  echo "    $PHOTO_DIR vorhanden, bleibt"
else
  # Gehört dem Benutzer, der installiert: Er kopiert die Bilder hinein. Der Dienst darf über seine Gruppe nur lesen.
  owner=${SUDO_USER:-root}
  install -d -m 755 -o root -g root "$(dirname "$PHOTO_DIR")"
  install -d -m 2750 -o "$owner" -g deneb "$PHOTO_DIR"
  echo "    $PHOTO_DIR angelegt, Bilder als Benutzer $owner hineinkopieren"
fi

echo "7/8 Herunterfahren"
if [[ -d /etc/polkit-1/rules.d ]]; then
  install -m 644 -o root -g root "$SRC/50-deneb-poweroff.rules" /etc/polkit-1/rules.d/50-deneb-poweroff.rules
  sleep 2 # polkit liest neue Regeln von selbst ein
  # Fragt nur, ob das Konto deneb es dürfte, und schaltet nichts aus.
  answer=$(runuser -u deneb -- busctl call org.freedesktop.login1 /org/freedesktop/login1 \
    org.freedesktop.login1.Manager CanPowerOff 2>&1) || true
  if [[ $answer == 's "yes"' ]]; then
    echo "    erlaubt: Einstellungen → Allgemein → Herunterfahren"
  else
    echo "    noch nicht erlaubt (Antwort: $answer) – der Knopf meldet dann einen Fehler"
  fi
else
  echo "    polkit fehlt (/etc/polkit-1/rules.d) – der Knopf bleibt ohne Wirkung"
fi

echo "8/8 Dienst"
install -m 644 -o root -g root "$SRC/deneb.service" /etc/systemd/system/deneb.service
systemctl daemon-reload
systemctl --quiet enable deneb.service
systemctl restart deneb.service
sleep 5
if ! systemctl is-active --quiet deneb.service; then
  journalctl -u deneb.service -n 30 --no-pager >&2 || true
  fail "der Dienst läuft nicht (Protokoll oben)"
fi

address=$(hostname -I | awk '{ print $1 }')
echo
echo "Fertig. Deneb läuft: http://localhost:5000 (im Heimnetz: http://$address:5000)"
echo "Zugangsdaten unter Einstellungen eingeben – am Pi selbst oder per VPN, im Heimnetz läuft HTTP unverschlüsselt."
