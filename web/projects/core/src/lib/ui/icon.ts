import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export type IconName =
  | 'car' | 'star' | 'wifi' | 'wifi-off' | 'moon' | 'chevron-left' | 'chevron-right' | 'chevrons-left' | 'chevrons-right' | 'refresh' | 'plus'
  | 'lock' | 'unlock' | 'thermometer' | 'warning' | 'pin' | 'gauge' | 'bell' | 'window' | 'hood' | 'bulb'
  | 'fan' | 'charge' | 'charge-filled' | 'door' | 'wrench' | 'parking' | 'info' | 'plug'
  | 'sun' | 'house' | 'pylon' | 'battery' | 'settings' | 'calendar';

/**
 * Inline-Stroke-Icons (24er viewBox) aus den Mockups. Farbe über `color` (currentColor),
 * Strichstärke über `stroke` (1.7–2.2).
 */
@Component({
  selector: 'dn-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg
      [attr.width]="size()"
      [attr.height]="size()"
      viewBox="0 0 24 24"
      aria-hidden="true"
      [style.stroke-width]="stroke()"
      [class.filled]="name() === 'charge-filled'"
    >
      @switch (name()) {
        @case ('car') {
          <svg:path d="M3 16.5v-3.2c0-.8.5-1.5 1.2-1.8l2.3-.9 2.4-3.2c.4-.5 1-.8 1.6-.8h4.3c.6 0 1.2.3 1.6.8l2.6 3.2 1.6.6c.8.3 1.4 1.1 1.4 2v3.3" />
          <svg:path d="M3 16.5h2.2M9.3 16.5h5.4M18.8 16.5H21" />
          <svg:circle cx="7.2" cy="16.8" r="2" />
          <svg:circle cx="16.8" cy="16.8" r="2" />
        }
        @case ('star') {
          <svg:path d="M12 2.5l2.6 6.3 6.6.5-5 4.4 1.6 6.6L12 16.8l-5.8 3.5 1.6-6.6-5-4.4 6.6-.5z" />
        }
        @case ('wifi') {
          <svg:path d="M2.5 9a14 14 0 0 1 19 0" />
          <svg:path d="M5.5 12.5a9.5 9.5 0 0 1 13 0" />
          <svg:path d="M8.7 16a5 5 0 0 1 6.6 0" />
          <svg:circle cx="12" cy="19.3" r="1" class="dot" />
        }
        @case ('wifi-off') {
          <svg:path d="M2.5 9a14 14 0 0 1 19 0" />
          <svg:path d="M8.7 16a5 5 0 0 1 6.6 0" />
          <svg:path d="M4 4l16 16" />
        }
        @case ('moon') {
          <svg:path d="M20 14.5A8.5 8.5 0 1 1 9.5 4a7 7 0 0 0 10.5 10.5z" />
        }
        @case ('settings') {
          <!-- Zahnrad mit 8 Zähnen (Fuß r 7,3, Kopf r 9,9) und Nabe -->
          <svg:path
            d="M10.17 4.93L10.54 2.21A9.9 9.9 0 0 1 13.46 2.21L13.83 4.93A7.3 7.3 0 0 1 15.71 5.71L17.89 4.04A9.9 9.9 0 0 1 19.96 6.11L18.29 8.29A7.3 7.3 0 0 1 19.07 10.17L21.79 10.54A9.9 9.9 0 0 1 21.79 13.46L19.07 13.83A7.3 7.3 0 0 1 18.29 15.71L19.96 17.89A9.9 9.9 0 0 1 17.89 19.96L15.71 18.29A7.3 7.3 0 0 1 13.83 19.07L13.46 21.79A9.9 9.9 0 0 1 10.54 21.79L10.17 19.07A7.3 7.3 0 0 1 8.29 18.29L6.11 19.96A9.9 9.9 0 0 1 4.04 17.89L5.71 15.71A7.3 7.3 0 0 1 4.93 13.83L2.21 13.46A9.9 9.9 0 0 1 2.21 10.54L4.93 10.17A7.3 7.3 0 0 1 5.71 8.29L4.04 6.11A9.9 9.9 0 0 1 6.11 4.04L8.29 5.71A7.3 7.3 0 0 1 10.17 4.93Z"
          />
          <svg:circle cx="12" cy="12" r="3" />
        }
        @case ('chevron-left') {
          <svg:path d="m15 5-7 7 7 7" />
        }
        @case ('chevron-right') {
          <svg:path d="m9 5 7 7-7 7" />
        }
        @case ('chevrons-left') {
          <svg:path d="m11.5 5-7 7 7 7M19 5l-7 7 7 7" />
        }
        @case ('chevrons-right') {
          <svg:path d="m5 5 7 7-7 7M12.5 5l7 7-7 7" />
        }
        @case ('refresh') {
          <svg:path d="M20 11.5A8 8 0 0 0 5.6 6.6L4 8.5" />
          <svg:path d="M4 4v4.5h4.5" />
          <svg:path d="M4 12.5a8 8 0 0 0 14.4 4.9L20 15.5" />
          <svg:path d="M20 20v-4.5h-4.5" />
        }
        @case ('plus') {
          <svg:path d="M12 5v14M5 12h14" />
        }
        @case ('lock') {
          <svg:rect x="4.5" y="10.5" width="15" height="10" rx="2" />
          <svg:path d="M8 10.5V7.5a4 4 0 0 1 8 0v3" />
        }
        @case ('unlock') {
          <svg:path d="M5 11h14v10H5zM8 11V7.5a4 4 0 0 1 7.6-1.7" />
        }
        @case ('thermometer') {
          <svg:path d="M10 14.2V4.5a2 2 0 0 1 4 0v9.7a4 4 0 1 1-4 0z" />
          <svg:path d="M12 11v5.5" />
        }
        @case ('warning') {
          <svg:path d="M12 3.5 2.8 19.5h18.4z" />
          <svg:path d="M12 10v4.5M12 17v.3" />
        }
        @case ('pin') {
          <svg:path d="M12 21s-7-7.2-7-12a7 7 0 0 1 14 0c0 4.8-7 12-7 12z" />
          <svg:circle cx="12" cy="9" r="2.5" />
        }
        @case ('gauge') {
          <svg:path d="M3.5 16a8.5 8.5 0 1 1 17 0" />
          <svg:path d="M12 16l4-5" />
        }
        @case ('bell') {
          <svg:path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z" />
          <svg:path d="M10 20.5a2 2 0 0 0 4 0" />
        }
        @case ('window') {
          <svg:path d="M4 20V9l6-5h10v16z" />
          <svg:path d="M4 11h16" />
        }
        @case ('hood') {
          <svg:path d="M3 15l3-6h12l3 6z" />
          <svg:path d="M3 15v3h18v-3" />
        }
        @case ('bulb') {
          <svg:path d="M9 18h6M10 21h4" />
          <svg:path d="M12 3a6 6 0 0 0-3.5 10.9c.6.5 1 1.2 1 2.1h5c0-.9.4-1.6 1-2.1A6 6 0 0 0 12 3z" />
        }
        @case ('fan') {
          <svg:path d="M12 3v18M4.2 7.5l15.6 9M4.2 16.5l15.6-9" />
        }
        @case ('charge') {
          <svg:path d="M13 2 5 13.5h5.5L10 22l8-11.5h-5.5z" />
        }
        @case ('charge-filled') {
          <svg:path d="M13 2 5 13.5h5.5L10 22l8-11.5h-5.5z" />
        }
        @case ('door') {
          <svg:path d="M5 21V4h10l4 4v13M12 12h1.5" />
        }
        @case ('wrench') {
          <svg:path d="M14.5 6.5a4 4 0 0 0 5 5L12 19a2.1 2.1 0 0 1-3-3l7.5-7.5a4 4 0 0 0-2-2z" />
        }
        @case ('parking') {
          <svg:rect x="4" y="4" width="16" height="16" rx="3" />
          <svg:path d="M10 16V8h3a2.5 2.5 0 0 1 0 5h-3" />
        }
        @case ('info') {
          <svg:circle cx="12" cy="12" r="8.5" />
          <svg:path d="M12 11v5.5M12 7.7v.3" />
        }
        @case ('plug') {
          <svg:path d="M9 3v4M15 3v4M7 7h10v4a5 5 0 0 1-10 0zM12 16v5" />
        }
        @case ('sun') {
          <svg:circle cx="12" cy="12" r="4" />
          <svg:path d="M12 2.5v2.2M12 19.3v2.2M2.5 12h2.2M19.3 12h2.2M5.3 5.3l1.6 1.6M17.1 17.1l1.6 1.6M5.3 18.7l1.6-1.6M17.1 6.9l1.6-1.6" />
        }
        @case ('house') {
          <svg:path d="M3.5 11 12 4l8.5 7" />
          <svg:path d="M5.5 9.5V20h13V9.5M10 20v-5h4v5" />
        }
        @case ('pylon') {
          <svg:path d="M7.5 21 12 3l4.5 18M5 7.5h14M8.6 13h6.8M8.2 16.5l7.6 4.5M15.8 16.5l-7.6 4.5" />
        }
        @case ('calendar') {
          <svg:rect x="3.5" y="5" width="17" height="15.5" rx="2.5" />
          <svg:path d="M3.5 10h17M8 2.8v4M16 2.8v4M8 14h.01M12 14h.01M16 14h.01M8 17.2h.01M12 17.2h.01" />
        }
        @case ('battery') {
          <svg:rect x="2.5" y="7" width="17" height="10" rx="2" />
          <svg:path d="M21.5 10.5v3" />
        }
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
    }
    svg {
      fill: none;
      stroke: currentColor;
      stroke-linecap: round;
      stroke-linejoin: round;
    }
    svg.filled {
      fill: currentColor;
      stroke: none;
    }
    .dot {
      fill: currentColor;
    }
  `,
})
export class Icon {
  readonly name = input.required<IconName>();
  readonly size = input(24);
  readonly stroke = input(1.9);
}
