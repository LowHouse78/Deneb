import { TestBed } from '@angular/core/testing';
import { DashboardApi } from '@deneb/core';
import { CONFIRM_MS, PowerOff } from './power-off';

async function render(power = { enabled: true, local: true }) {
  const api = { power: async () => power, powerOff: vi.fn(async () => undefined as void) };
  TestBed.configureTestingModule({ providers: [{ provide: DashboardApi, useValue: api }] });
  const fixture = TestBed.createComponent(PowerOff);
  const el = fixture.nativeElement as HTMLElement;
  const settle = async (ms = 0) => {
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(ms);
    fixture.detectChanges();
  };
  await settle();
  const buttons = () => [...el.querySelectorAll('button')].map((b) => b.textContent!.trim());
  const click = async (label: string) => {
    [...el.querySelectorAll('button')].find((b) => b.textContent!.trim() === label)!.click();
    await settle();
  };
  return { api, el, buttons, click, settle };
}

describe('PowerOff', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('fährt erst nach der Rückfrage herunter', async () => {
    const { api, el, buttons, click } = await render();
    await click('Herunterfahren');
    expect(buttons()).toEqual(['Jetzt herunterfahren', 'Abbrechen']);
    expect(api.powerOff).not.toHaveBeenCalled();

    await click('Jetzt herunterfahren');
    expect(api.powerOff).toHaveBeenCalledOnce();
    expect(buttons()).toEqual([]);
    expect(el.textContent).toContain('Trenne den Strom erst');
  });

  it('vergisst die Rückfrage nach „Abbrechen“ und nach einiger Zeit', async () => {
    const { api, buttons, click, settle } = await render();
    await click('Herunterfahren');
    await click('Abbrechen');
    expect(buttons()).toEqual(['Herunterfahren']);

    await click('Herunterfahren');
    await settle(CONFIRM_MS);
    expect(buttons()).toEqual(['Herunterfahren']);
    expect(api.powerOff).not.toHaveBeenCalled();
  });

  it('meldet, wenn es nicht geklappt hat, und lässt es noch einmal versuchen', async () => {
    const { api, el, buttons, click } = await render();
    api.powerOff.mockRejectedValueOnce(new Error('500'));
    await click('Herunterfahren');
    await click('Jetzt herunterfahren');
    expect(el.querySelector('[role="alert"]')).not.toBeNull();
    expect(buttons()).toEqual(['Herunterfahren']);
  });

  it('bietet es an anderen Geräten nicht an und fehlt, wo es nicht erlaubt ist', async () => {
    const remote = await render({ enabled: true, local: false });
    expect(remote.buttons()).toEqual([]);
    expect(remote.el.textContent).toContain('Nur direkt am Display');

    TestBed.resetTestingModule();
    const dev = await render({ enabled: false, local: true });
    expect(dev.el.textContent!.trim()).toBe('');
  });
});
