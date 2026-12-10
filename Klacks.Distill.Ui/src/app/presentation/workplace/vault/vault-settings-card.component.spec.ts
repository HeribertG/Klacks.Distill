// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { formatShortTimestamp, formatTime } from '../../../domain/helpers/date-format.helper';
import { VaultOverview } from '../../../domain/models/vault/vault-overview.interface';
import { VaultPairingCode } from '../../../domain/models/vault/vault-pairing-code.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { noAnimationProvider } from '../../../testing/real-modal.testing';
import { secretPlacesIn, secretPlacesOutsideThePage } from '../../../testing/secret-leak.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import {
  VAULT_PAIRING_CODE,
  emptyVaultOverview,
  vaultDeviceOf,
  vaultOverviewOf,
  vaultPairingCodeOf,
} from '../../../testing/vault.testing';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../toast/toast.service';
import { WAIT } from '../../../application/polling/wait.token';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { VaultSettingsCardComponent } from './vault-settings-card.component';

const VAULT_URL = '/api/vault';
const PAIRING_CODE_URL = '/api/vault/pairing-code';
const DEVICE_URL = '/api/vault/devices/device-1';
const EXTENSION_URL = '/api/vault/extension';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const CREATED = { status: 201, statusText: 'Created' };
const NOW = '2026-12-08T10:00:00Z';
const SECOND_CODE = 'WXYZ-2345';
const SECOND_EXPIRY = '2026-12-08T10:15:00Z';
const MILLISECONDS_PER_MINUTE = 60_000;
const ACTIVE_DEVICE = vaultDeviceOf();
const NEVER_USED_DEVICE = vaultDeviceOf({ id: 'device-2', name: 'Edge at home', lastUsedUtc: null });
const REVOKED_DEVICE = vaultDeviceOf({ id: 'device-3', name: 'Old laptop', revokedUtc: '2026-12-05T08:00:00Z' });

describe('VaultSettingsCardComponent', () => {
  let fixture: ComponentFixture<VaultSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;

  const create = async (overview: VaultOverview | null = emptyVaultOverview()): Promise<void> => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [VaultSettingsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        noAnimationProvider,
        { provide: WAIT, useFactory: () => wait.wait },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(VaultSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    answerRead(overview);
    await settle(fixture);
  };

  const answerRead = (overview: VaultOverview | null): void => {
    const request = http.expectOne({ method: 'GET', url: VAULT_URL });
    if (overview === null) request.flush(null, { status: 500, statusText: 'Server Error' });
    else request.flush(overview);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const devices = (): HTMLElement[] => Array.from(host.querySelectorAll('ul#vault-devices > li'));
  const part = (row: HTMLElement, name: string): HTMLElement => row.querySelector(`.${name}`) as HTMLElement;
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };
  const afterClick = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };
  const validCode = (): VaultPairingCode => vaultPairingCodeOf({ expiresUtc: new Date(Date.now() + 10 * MILLISECONDS_PER_MINUTE).toISOString() });
  const showCode = async (code = validCode()): Promise<void> => {
    field('vault-pairing-create').click();
    await settle(fixture);
    http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(code, CREATED);
    await settle(fixture);
  };
  const showCodeUnderFakeTime = (code = vaultPairingCodeOf()): void => {
    field('vault-pairing-create').click();
    fixture.detectChanges();
    http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(code, CREATED);
    fixture.detectChanges();
  };
  const startFakeTime = (): void => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date(NOW));
  };

  afterEach(() => {
    try {
      vi.useRealTimers();
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      vi.restoreAllMocks();
    }
  });

  describe('the card', () => {
    it('has the title, reads the overview once when it opens, and says that no vault is set up yet', async () => {
      await create();

      expect(textOf(host.querySelector('h3#vault-title'))).toBe('Channel vault');
      expect(textOf(field('vault-status'))).toBe('No vault set up yet. Pair the extension and set a vault password in it.');
      expect(devices().length).toBe(0);
      expect(textOf(field('vault-devices-empty'))).toBe('No browser paired yet.');
    });

    it('explains what the vault is, with the loss of the vault password, and where the extension comes from', async () => {
      await create();

      expect(textOf(field('vault-intro'))).toContain('browser extension "Distill Channel Vault"');
      expect(textOf(field('vault-intro'))).toContain('If you forget the vault password, the vault is lost');
      expect(textOf(field('vault-extension'))).toContain('chrome://extensions');
      expect(textOf(field('vault-extension'))).toContain('Load unpacked');
      expect(textOf(field('vault-extension'))).toContain('not the search field');
      expect(textOf(field('vault-extension'))).toContain('puzzle');
      expect(textOf(field('vault-extension'))).not.toContain('npm');
    });

    it('downloads the packed extension from its icon and saves it under its file name', async () => {
      await create();
      const created = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:vault-extension');
      const revoked = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
      const clicked = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
        expect(this.download).toBe('distill-vault-extension.zip');
        expect(this.href).toBe('blob:vault-extension');
      });

      expect(field('vault-extension-download').getAttribute('title')).toBe('Download the extension (ZIP)');
      field('vault-extension-download').click();
      await settle(fixture);
      http.expectOne({ method: 'GET', url: EXTENSION_URL }).flush(new Blob(['PK'], { type: 'application/zip' }));
      await settle(fixture);

      expect(created).toHaveBeenCalledOnce();
      expect(clicked).toHaveBeenCalledOnce();
      expect(revoked).toHaveBeenCalledWith('blob:vault-extension');
      expect(field('vault-error').textContent?.trim()).toBe('');
    });

    it('says so when this installation has no packed extension', async () => {
      await create();

      field('vault-extension-download').click();
      await settle(fixture);
      http.expectOne({ method: 'GET', url: EXTENSION_URL }).flush(new Blob(), { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(textOf(field('vault-error'))).toContain('This installation has no extension package');
    });

    it('shows every command as an icon with a tooltip and no text', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));

      const buttons = Array.from(host.querySelectorAll('button:not(.explanation-toggle):not(.explanation-speak)'));
      expect(buttons.length).toBeGreaterThan(1);
      for (const button of buttons) {
        expect(button.getAttribute('title')).toBeTruthy();
        expect(button.getAttribute('aria-label')).toBe(button.getAttribute('title'));
        expect(textOf(button)).toBe('');
      }
      expect(host.querySelector('form, button[type="submit"]')).toBeNull();
    });

    it('shows a load error with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('vault-load-error'))).toContain('That did not work. Please try again.');
      field('vault-reload').click();
      await settle(fixture);
      answerRead(emptyVaultOverview());
      await settle(fixture);

      expect(field('vault-load-error')).toBeNull();
    });

    it('marks the key as the next step only while no browser is paired', async () => {
      await create();
      expect(field('vault-pairing-create').classList.contains('tone-attention')).toBe(true);
    });

    it('does not mark the key when a browser is paired', async () => {
      await create(vaultOverviewOf());
      expect(field('vault-pairing-create').classList.contains('tone-attention')).toBe(false);
    });
  });

  describe('the status and the paired browsers', () => {
    it('says how many logins are stored', async () => {
      await create(vaultOverviewOf({ entryCount: 3 }));

      expect(textOf(field('vault-status'))).toBe('Vault set up, 3 logins stored.');
    });

    it('says one login in the singular', async () => {
      await create(vaultOverviewOf({ entryCount: 1 }));

      expect(textOf(field('vault-status'))).toBe('Vault set up, 1 login stored.');
    });

    it('lists name, when it was paired and when it was last used, with a disconnect icon for an active browser', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));

      const row = devices()[0];
      expect(textOf(part(row, 'name'))).toBe('Chrome on the office PC');
      expect(textOf(part(row, 'created'))).toBe(`Paired ${formatShortTimestamp(ACTIVE_DEVICE.createdUtc, 'en', Date.now())}`);
      expect(textOf(part(row, 'last-used'))).toBe(`Last used ${formatShortTimestamp(ACTIVE_DEVICE.lastUsedUtc, 'en', Date.now())}`);
      expect(row.querySelector('button.revoke')?.getAttribute('aria-label')).toBe('Disconnect the browser «Chrome on the office PC»');
    });

    it('says "never used" for a browser that never asked for the vault', async () => {
      await create(vaultOverviewOf({ devices: [NEVER_USED_DEVICE] }));

      expect(textOf(part(devices()[0], 'last-used'))).toBe('Never used');
    });

    it('shows a disconnected browser with its state and without a disconnect icon', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE, REVOKED_DEVICE] }));

      const row = devices()[1];
      expect(textOf(part(row, 'name'))).toBe('Old laptop');
      expect(textOf(part(row, 'revoked'))).toBe(`Disconnected ${formatShortTimestamp(REVOKED_DEVICE.revokedUtc, 'en', Date.now())}`);
      expect(row.querySelector('button.revoke')).toBeNull();
      expect(host.querySelectorAll('button.revoke').length).toBe(1);
    });
  });

  describe('the copy icons of the pairing box', () => {
    let clipboard: { writeText: ReturnType<typeof vi.fn> };

    beforeEach(() => {
      clipboard = { writeText: vi.fn().mockResolvedValue(undefined) };
      Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
    });

    it('copies the code and the address on a click and marks the icon with a check for a moment', async () => {
      await create();
      await showCode();
      const copyCode = field<HTMLButtonElement>('vault-pairing-code-copy');
      expect(copyCode.getAttribute('aria-label')).toBe('Copy pairing code');
      expect(textOf(copyCode)).toBe('');

      copyCode.click();
      await afterClick();

      expect(clipboard.writeText).toHaveBeenCalledWith(VAULT_PAIRING_CODE);
      expect(field('vault-pairing-code-copy').getAttribute('aria-label')).toBe('Copied');

      field<HTMLButtonElement>('vault-pairing-address-copy').click();
      await afterClick();

      expect(clipboard.writeText).toHaveBeenLastCalledWith(window.location.origin);
      expect(field('vault-pairing-address-copy').getAttribute('aria-label')).toBe('Copied');
      expect(field('vault-pairing-code-copy').getAttribute('aria-label')).toBe('Copy pairing code');
    });

    it('keeps the code out of every attribute, also of the copy icons', async () => {
      await create();
      await showCode();
      field<HTMLButtonElement>('vault-pairing-code-copy').click();
      await afterClick();

      expect(secretPlacesIn(host, VAULT_PAIRING_CODE)).toEqual(['code#text']);
      expect(secretPlacesOutsideThePage(VAULT_PAIRING_CODE)).toEqual([]);
    });

    it('says in the error line how to copy by hand when the clipboard refuses', async () => {
      await create();
      await showCode();
      clipboard.writeText.mockRejectedValue(new Error('denied'));

      field<HTMLButtonElement>('vault-pairing-code-copy').click();
      await afterClick();

      expect(textOf(field('vault-error'))).toBe('Copying did not work. Select the text and copy it with Ctrl+C.');
      expect(field('vault-pairing-code-copy').getAttribute('aria-label')).toBe('Copy pairing code');
    });
  });

  describe('keeping the card up to date', () => {
    it('reads the overview again while a code is shown and takes the code away once a new browser paired with it', async () => {
      await create(vaultOverviewOf({ initialized: false, entryCount: 0, devices: [REVOKED_DEVICE] }));
      await showCode();
      expect(wait.requested).toEqual([3000]);

      wait.elapse();
      answerRead(vaultOverviewOf({ initialized: false, entryCount: 0, devices: [REVOKED_DEVICE] }));
      await settle(fixture);
      expect(field('vault-pairing-code')).not.toBeNull();

      wait.elapse();
      answerRead(vaultOverviewOf({ initialized: false, entryCount: 0, devices: [REVOKED_DEVICE, ACTIVE_DEVICE] }));
      await settle(fixture);

      expect(field('vault-pairing-code')).toBeNull();
      expect(toastTexts()).toEqual(['"Chrome on the office PC" is now paired.']);
      expect(devices().length).toBe(2);
      expect(wait.pendingCount).toBe(0);
    });

    it('counts a browser that was already active when the code was shown as no new pairing', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));
      await showCode();

      wait.elapse();
      answerRead(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));
      await settle(fixture);

      expect(field('vault-pairing-code')).not.toBeNull();
      expect(toastTexts()).toEqual([]);
    });

    it('shows no error when a read in between fails, and keeps what it showed', async () => {
      await create(vaultOverviewOf());
      await showCode();

      wait.elapse();
      answerRead(null);
      await settle(fixture);

      expect(field('vault-load-error')).toBeNull();
      expect(textOf(field('vault-status'))).toContain('3');
    });

    it('stops reading when the code runs out', async () => {
      await create();
      startFakeTime();
      showCodeUnderFakeTime();

      vi.advanceTimersByTime(10 * MILLISECONDS_PER_MINUTE);
      fixture.detectChanges();

      expect(wait.pendingCount).toBe(0);
    });

    it('reads the overview again when the window gets the focus back, so stored logins show without a reload', async () => {
      await create();

      window.dispatchEvent(new Event('focus'));
      answerRead(vaultOverviewOf({ entryCount: 2 }));
      await settle(fixture);

      expect(textOf(field('vault-status'))).toContain('2');
    });
  });

  describe('the pairing code', () => {
    it('sends a POST without a body and shows the code, the address of Distill, until when it is valid and what to do with it', async () => {
      await create();
      const valid = validCode();

      field('vault-pairing-create').click();
      await settle(fixture);
      const request = http.expectOne({ method: 'POST', url: PAIRING_CODE_URL });
      expect(request.request.body).toBeNull();
      request.flush(valid, CREATED);
      await settle(fixture);

      expect(textOf(field('vault-pairing-code'))).toBe(VAULT_PAIRING_CODE);
      expect(textOf(field('vault-pairing-address'))).toBe(window.location.origin);
      expect(textOf(field('vault-pairing-expires'))).toBe(`Valid until ${formatTime(valid.expiresUtc, 'en')}, usable once.`);
      expect(textOf(field('vault-pairing-hint'))).toContain('enter the address and the code there');
    });

    it('stands only as the text of one element: in no attribute, no field, and nowhere outside the page', async () => {
      await create();

      await showCode();

      expect(secretPlacesIn(host, VAULT_PAIRING_CODE)).toEqual(['code#text']);
      expect(secretPlacesOutsideThePage(VAULT_PAIRING_CODE)).toEqual([]);
      expect(toastTexts()).toEqual([]);
    });

    it('stays while the code is valid and disappears when the clock passes its expiry', async () => {
      await create();
      startFakeTime();

      showCodeUnderFakeTime();
      vi.advanceTimersByTime(10 * MILLISECONDS_PER_MINUTE - 1);
      fixture.detectChanges();
      expect(field('vault-pairing-code')).not.toBeNull();

      vi.advanceTimersByTime(1);
      fixture.detectChanges();

      expect(field('vault-pairing-code')).toBeNull();
      expect(field('vault-pairing-expires')).toBeNull();
      expect(document.documentElement.outerHTML).not.toContain(VAULT_PAIRING_CODE);
    });

    it('is replaced by a newer code, and the old expiry no longer takes the new code away', async () => {
      await create();
      startFakeTime();

      showCodeUnderFakeTime();
      vi.advanceTimersByTime(5 * MILLISECONDS_PER_MINUTE);
      showCodeUnderFakeTime(vaultPairingCodeOf({ code: SECOND_CODE, expiresUtc: SECOND_EXPIRY }));
      vi.advanceTimersByTime(5 * MILLISECONDS_PER_MINUTE);
      fixture.detectChanges();

      expect(textOf(field('vault-pairing-code'))).toBe(SECOND_CODE);
      expect(document.documentElement.outerHTML).not.toContain(VAULT_PAIRING_CODE);

      vi.advanceTimersByTime(5 * MILLISECONDS_PER_MINUTE);
      fixture.detectChanges();

      expect(field('vault-pairing-code')).toBeNull();
    });

    it('shows no code at all when it already ran out on arrival', async () => {
      await create();
      startFakeTime();

      showCodeUnderFakeTime(vaultPairingCodeOf({ expiresUtc: '2026-12-08T09:59:00Z' }));

      expect(field('vault-pairing-code')).toBeNull();
      expect(document.documentElement.outerHTML).not.toContain(VAULT_PAIRING_CODE);
    });

    it('is gone, with its timer, when the card is destroyed', async () => {
      await create();
      startFakeTime();
      showCodeUnderFakeTime();
      const shown = vi.getTimerCount();

      fixture.destroy();

      expect(vi.getTimerCount()).toBeLessThan(shown);
    });

    it('shows that the request was not valid for a 400 and no code', async () => {
      await create();

      field('vault-pairing-create').click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(textOf(field('vault-error'))).toBe('The request was not valid.');
      expect(field('vault-pairing-code')).toBeNull();
      expect(toastTexts()).toEqual([]);
      http.expectNone({ method: 'POST', url: PAIRING_CODE_URL });
    });

    it('shows the generic text when the fresh sign-in was refused (403), and no code', async () => {
      await create();

      field('vault-pairing-create').click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(null, { status: 403, statusText: 'Forbidden' });
      await settle(fixture);

      expect(textOf(field('vault-error'))).toBe('That did not work. Please try again.');
      expect(field('vault-pairing-code')).toBeNull();
    });

    it('clears an old error when a code is created', async () => {
      await create();
      field('vault-pairing-create').click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(textOf(field('vault-error'))).not.toBe('');

      await showCode();

      expect(textOf(field('vault-error'))).toBe('');
    });
  });

  describe('disconnecting a browser', () => {
    it('asks first, with the name of the browser, and sends nothing before the answer', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'vault.revoke.title',
        message: 'Disconnect the browser «Chrome on the office PC»? It can no longer load any logins afterwards.',
        confirmKey: 'vault.revoke.confirm',
      });
      http.expectNone({ method: 'DELETE', url: DEVICE_URL });
      expect(host.querySelector<HTMLButtonElement>('button.revoke')?.disabled).toBe(true);
    });

    it('sends nothing when the question is cancelled and allows the next action', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));
      mockModal(Promise.reject(new Error('dismissed')));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: DEVICE_URL });
      expect(host.querySelector<HTMLButtonElement>('button.revoke')?.disabled).toBe(false);
    });

    it('disconnects after the confirmation, reloads the list and says so', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));
      mockModal(Promise.resolve(true));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: DEVICE_URL }).flush(null, NO_CONTENT);
      await settle(fixture);
      answerRead(vaultOverviewOf({ devices: [{ ...ACTIVE_DEVICE, revokedUtc: '2026-12-08T11:00:00Z' }] }));
      await settle(fixture);

      expect(devices().length).toBe(1);
      expect(part(devices()[0], 'revoked')).not.toBeNull();
      expect(host.querySelectorAll('button.revoke').length).toBe(0);
      expect(toastTexts()).toEqual(['Browser disconnected.']);
    });

    it('says a browser is gone when the API does not know it, and reloads the list', async () => {
      await create(vaultOverviewOf({ devices: [ACTIVE_DEVICE] }));
      mockModal(Promise.resolve(true));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: DEVICE_URL }).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);
      answerRead(vaultOverviewOf({ devices: [] }));
      await settle(fixture);

      expect(textOf(field('vault-error'))).toBe('This browser is no longer paired.');
      expect(devices().length).toBe(0);
      expect(toastTexts()).toEqual([]);
    });
  });

  describe('deleting the vault', () => {
    it('offers no deletion while no vault is set up', async () => {
      await create();

      expect(field('vault-delete')).toBeNull();
    });

    it('asks first, says that every stored login is gone, and sends nothing before the answer', async () => {
      await create(vaultOverviewOf());
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      field('vault-delete').click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'vault.delete.title',
        message:
          'Every stored login is deleted. The paired browsers stay paired and ask for a new vault password.',
        confirmKey: 'vault.delete.confirm',
      });
      http.expectNone({ method: 'DELETE', url: VAULT_URL });
      expect(field<HTMLButtonElement>('vault-delete').disabled).toBe(true);
    });

    it('sends nothing when the question is cancelled', async () => {
      await create(vaultOverviewOf());
      mockModal(Promise.reject(new Error('dismissed')));

      field('vault-delete').click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: VAULT_URL });
      expect(field<HTMLButtonElement>('vault-delete').disabled).toBe(false);
    });

    it('deletes after the confirmation, reloads the overview and says so', async () => {
      await create(vaultOverviewOf());
      mockModal(Promise.resolve(true));

      field('vault-delete').click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: VAULT_URL }).flush(null, NO_CONTENT);
      await settle(fixture);
      answerRead(vaultOverviewOf({ initialized: false, entryCount: 0 }));
      await settle(fixture);

      expect(textOf(field('vault-status'))).toBe('No vault set up yet. Pair the extension and set a vault password in it.');
      expect(field('vault-delete')).toBeNull();
      expect(toastTexts()).toEqual(['Vault deleted.']);
    });

    it('shows the refusal and keeps the vault when the deletion fails', async () => {
      await create(vaultOverviewOf());
      mockModal(Promise.resolve(true));

      field('vault-delete').click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: VAULT_URL }).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(textOf(field('vault-error'))).toBe('That did not work. Please try again.');
      expect(toastTexts()).toEqual([]);
      http.expectNone({ method: 'GET', url: VAULT_URL });
    });
  });
});
