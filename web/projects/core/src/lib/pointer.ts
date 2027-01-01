/**
 * Stelle des Zeigers im Element, waagerecht: 0 = linker, 1 = rechter Rand (auch darüber hinaus); `null` ohne Breite.
 *
 * Verkleinert wird die Oberfläche per `transform` oder, auf Handys, per `zoom` (siehe `Stage` der Shell). Unter `zoom`
 * liefern ältere Browser (Chrome vor 128) das Rechteck in Entwurfspixeln, die Zeigerposition aber in Fensterpixeln.
 */
export function pointerFraction(event: MouseEvent, element: HTMLElement): number | null {
  const rect = element.getBoundingClientRect();
  if (rect.width <= 0) {
    return null;
  }
  const zoom = Number(element.closest<HTMLElement>('[style*="zoom"]')?.style.getPropertyValue('zoom')) || 1;
  const unscaled = zoom !== 1 && Math.abs(rect.width - element.offsetWidth) <= 1;
  const factor = unscaled ? zoom : 1;
  return (event.clientX - rect.left * factor) / (rect.width * factor);
}
