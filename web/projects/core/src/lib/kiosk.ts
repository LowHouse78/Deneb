import { DOCUMENT, Injectable, inject } from '@angular/core';

const STORAGE_KEY = 'deneb.kiosk';

/**
 * Kiosk am Pi-Display: `deploy/deneb-kiosk.sh` öffnet `/?kiosk`. Dann kein Mauszeiger (Touch verschiebt ihn sonst
 * sichtbar mit) und kein Kontextmenü bei langem Drücken. Bleibt im Browserprofil gespeichert, `?kiosk=0` schaltet ab.
 * Klasse `.kiosk` am `<html>`-Element (Styles in `deneb.css`).
 */
@Injectable({ providedIn: 'root' })
export class KioskMode {
  private readonly document = inject(DOCUMENT);

  readonly active: boolean;

  constructor() {
    const window = this.document.defaultView;
    const storage = window?.localStorage;
    const param = new URLSearchParams(window?.location.search ?? '').get('kiosk');
    if (param !== null) {
      storage?.setItem(STORAGE_KEY, param === '0' ? '0' : '1');
    }
    this.active = storage?.getItem(STORAGE_KEY) === '1';
    this.document.documentElement.classList.toggle('kiosk', this.active);
    if (this.active) {
      // In Eingabefeldern bleibt das Menü (Einfügen), sonst zeigte Chromium Zurück, Neu laden, Drucken …
      this.document.addEventListener('contextmenu', (event) => {
        if (!(event.target instanceof HTMLInputElement)) {
          event.preventDefault();
        }
      });
    }
  }
}
