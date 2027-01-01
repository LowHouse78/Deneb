/** Kachelgröße im 4 × 2-Raster des Startbildschirms (wie `TileSize` im Backend). */
export type TileSize = 'Small1x1' | 'Wide2x1' | 'Large2x2';

/** Eintrag aus `GET /api/plugins` (Zeiten als ISO-8601 in UTC). */
export interface PluginInfo {
  readonly id: string;
  readonly name: string;
  readonly tileSize: TileSize;
  readonly pollIntervalSeconds: number;
  /** Letzter erfolgreicher Abruf („Abgerufen HH:MM“). */
  readonly lastRefresh: string | null;
  /** Letzter Versuch, erfolgreich oder nicht. */
  readonly lastAttempt: string | null;
  /** Fehler des letzten Versuchs; `null`, wenn er geklappt hat. */
  readonly lastError: string | null;
}

/** Art eines Zugangsdaten-Felds (wie `CredentialKind` im Backend). */
export type CredentialKind = 'Secret' | 'Identifier' | 'Address' | 'Generated' | 'SecretAddress' | 'Text';

/** Woher der wirksame Wert kommt: in Deneb gespeichert, aus appsettings/user-secrets/Umgebung, oder nirgends. */
export type CredentialSource = 'Stored' | 'Configuration' | 'Missing';

/** Feld aus `GET /api/plugins/{id}/credentials`. Geheimnisse kommen nie zurück, Kennungen nur gekürzt. */
export interface CredentialField {
  /** Konfigurationsschlüssel, z. B. `Toyota:Password`; zugleich Schlüssel beim Speichern. */
  readonly key: string;
  readonly label: string;
  readonly kind: CredentialKind;
  readonly hint: string | null;
  readonly required: boolean;
  /** Überschrift zusammengehöriger, aufeinander folgender Felder („Kalender 1“), sonst `null`. */
  readonly group: string | null;
  readonly source: CredentialSource;
  /** `null` bei Geheimnissen; gekürzt bei Kennungen („ma•••@example.com“); Adressen und Texte im Klartext. */
  readonly display: string | null;
}

export interface CredentialsStatus {
  readonly fields: readonly CredentialField[];
}

/** Antwort beim Erzeugen eines Schlüssels: `value` kommt nur dieses eine Mal im Klartext. */
export interface GeneratedCredential extends CredentialsStatus {
  readonly value: string;
}

/** Helligkeit des Displays: die vorher eingestellte, abgedunkelt oder so hell wie möglich (wie `DisplayLevel` im Backend). */
export type DisplayLevel = 'Normal' | 'Dimmed' | 'Full';

/** Antwort von `GET /api/power`. */
export interface PowerStatus {
  /** Herunterfahren ist auf dem Gerät des Hosts eingeschaltet (nur auf dem Pi). */
  readonly enabled: boolean;
  /** Dieser Browser läuft auf dem Gerät selbst und darf es herunterfahren. */
  readonly local: boolean;
}

/** Antwort von `GET /api/slideshow`. */
export interface SlideshowStatus {
  /** Ordner auf dem Gerät, in den die Bilder gehören. */
  readonly path: string;
  /** Anzahl der Bilder darin. */
  readonly count: number;
}

/** Antwort von `/api/display`. */
export interface DisplayStatus {
  /** Es gibt ein Display mit regelbarer Helligkeit, und der Host darf sie ändern. */
  readonly available: boolean;
}
