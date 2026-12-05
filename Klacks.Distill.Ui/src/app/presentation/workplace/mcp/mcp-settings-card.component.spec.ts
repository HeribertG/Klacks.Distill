// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { formatShortTimestamp } from '../../../domain/helpers/date-format.helper';
import { McpKeySummary } from '../../../domain/models/mcp/mcp-key-summary.interface';
import { McpSettings } from '../../../domain/models/mcp/mcp-settings.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { MCP_PLAIN_KEY, mcpKeyCreatedOf, mcpKeyOf, mcpSettingsOf } from '../../../testing/mcp.testing';
import { inModal, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../testing/real-modal.testing';
import { secretPlacesIn, secretPlacesOutsideThePage } from '../../../testing/secret-leak.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../toast/toast.service';
import { McpKeyDialogComponent } from './mcp-key-dialog.component';
import { McpSettingsCardComponent } from './mcp-settings-card.component';

const SETTINGS_URL = '/api/mcp/settings';
const KEYS_URL = '/api/mcp/tokens';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const ACTIVE = mcpKeyOf();
const UNMASKED = mcpKeyOf({ id: 'key-3', label: 'Open tool', displaySuffix: 'aB3d', masking: 'Unmasked', lastUsedUtc: null, callsLast30Days: 0 });
const EXPIRED = mcpKeyOf({ id: 'key-4', label: 'Old tool', displaySuffix: 'zz99', state: 'Expired', expiresUtc: '2026-11-01T08:00:00Z' });
const REVOKED = mcpKeyOf({ id: 'key-5', label: 'Lost laptop', displaySuffix: 'q1w2', state: 'Revoked', revokedUtc: '2026-12-02T08:00:00Z' });

describe('McpSettingsCardComponent', () => {
  let fixture: ComponentFixture<McpSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (settings: McpSettings | null = mcpSettingsOf(), keys: readonly McpKeySummary[] | null = [ACTIVE]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [McpSettingsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(McpSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    answerReads(settings, keys);
    await settle(fixture);
  };

  const answerReads = (settings: McpSettings | null, keys: readonly McpKeySummary[] | null): void => {
    const failure = { status: 500, statusText: 'Server Error' };
    const settingsRequest = http.expectOne({ method: 'GET', url: SETTINGS_URL });
    if (settings === null) settingsRequest.flush(null, failure);
    else settingsRequest.flush(settings);
    const keysRequest = http.expectOne({ method: 'GET', url: KEYS_URL });
    if (keys === null) keysRequest.flush(null, failure);
    else keysRequest.flush(keys);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('tbody tr'));
  const cell = (row: HTMLElement, name: string): HTMLElement => row.querySelector(`td.${name}`) as HTMLElement;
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
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: SETTINGS_URL });

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      vi.restoreAllMocks();
    }
  });

  describe('the card', () => {
    it('has the title, says that tools only read, and shows every command as an icon with a tooltip and no text', async () => {
      await create();

      expect(textOf(host.querySelector('h3#mcp-title'))).toBe('External AI tools (MCP)');
      expect(textOf(field('mcp-note'))).toContain('They only read: they cannot change, send or delete anything.');
      expect(textOf(field('mcp-privacy'))).toContain('only as placeholders such as NAME-0001');
      expect(textOf(field('mcp-privacy'))).toContain('«Only notify»');
      const buttons = Array.from(host.querySelectorAll('button:not(.explanation-toggle):not(.explanation-speak)'));
      expect(buttons.length).toBeGreaterThan(0);
      for (const button of buttons) {
        expect(button.getAttribute('title')).toBeTruthy();
        expect(button.getAttribute('aria-label')).toBe(button.getAttribute('title'));
        expect(textOf(button)).toBe('');
      }
      expect(host.querySelector('form, button[type="submit"]')).toBeNull();
    });

    it('reads the switch and the keys once, when it opens, and shows the instructions to connect a tool', async () => {
      await create();

      expect(host.querySelector('app-mcp-connect-instructions')).not.toBeNull();
      expect(textOf(field('mcp-connect-address'))).toBe('http://127.0.0.1:5080/mcp');
    });

    it('shows a load error for each read with an icon command to load again', async () => {
      await create(null, null);

      expect(textOf(field('mcp-settings-load-error'))).toContain('That did not work. Please try again.');
      expect(textOf(field('mcp-keys-load-error'))).toContain('That did not work. Please try again.');
      field('mcp-keys-reload').click();
      await settle(fixture);
      answerReads(mcpSettingsOf(), [ACTIVE]);
      await settle(fixture);

      expect(field('mcp-settings-load-error')).toBeNull();
      expect(field('mcp-keys-load-error')).toBeNull();
      expect(rows().length).toBe(1);
    });
  });

  describe('the switch', () => {
    it('is off by default and says what off means', async () => {
      await create();

      expect(field<HTMLInputElement>('mcp-enabled').checked).toBe(false);
      expect(field<HTMLInputElement>('mcp-enabled').getAttribute('role')).toBe('switch');
      expect(textOf(field('mcp-enabled-hint'))).toContain('Off by default.');
      expect(textOf(field('mcp-enabled-hint'))).toContain('Switching it off does not revoke the keys.');
    });

    it('switches on with a PUT, reloads the state and says it is saved', async () => {
      await create();

      field<HTMLInputElement>('mcp-enabled').click();
      await settle(fixture);
      const request = put();
      expect(request.request.body).toEqual({ enabled: true });
      request.flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(mcpSettingsOf({ enabled: true }));
      await settle(fixture);

      expect(field<HTMLInputElement>('mcp-enabled').checked).toBe(true);
      expect(toastTexts()).toEqual(['Saved.']);
    });

    it('switches off with a PUT of enabled false', async () => {
      await create(mcpSettingsOf({ enabled: true }));

      field<HTMLInputElement>('mcp-enabled').click();
      await settle(fixture);

      expect(put().request.body).toEqual({ enabled: false });
    });

    it('takes the switch back and says why when the API refuses', async () => {
      await create();

      field<HTMLInputElement>('mcp-enabled').click();
      await settle(fixture);
      put().flush({ result: 'DisabledByConfiguration' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(field<HTMLInputElement>('mcp-enabled').checked).toBe(false);
      expect(textOf(field('mcp-error'))).toBe('The configuration of this installation forbids external AI tools.');
      expect(toastTexts()).toEqual([]);
    });

    it('is disabled, with the reason, when the configuration of the installation forbids the access', async () => {
      await create(mcpSettingsOf({ allowedByConfiguration: false }));

      expect(field<HTMLInputElement>('mcp-enabled').disabled).toBe(true);
      expect(textOf(field('mcp-forbidden'))).toBe('The configuration of this installation forbids external AI tools.');
    });

    it('is disabled in the internet mode, which says the access follows later, also under the address', async () => {
      await create(mcpSettingsOf({ internetMode: true }));

      expect(field<HTMLInputElement>('mcp-enabled').disabled).toBe(true);
      expect(field('mcp-forbidden')).toBeNull();
      expect(textOf(field('mcp-internet-mode'))).toBe(
        'External AI tools are not available in the internet mode yet. Access over the internet follows later.',
      );
      expect(textOf(field('mcp-connect-internet-later'))).toContain('Access for AI tools over the internet follows later');
    });

    it('shows no internet note in the local mode', async () => {
      await create(mcpSettingsOf());

      expect(field('mcp-internet-mode')).toBeNull();
      expect(field('mcp-connect-internet-later')).toBeNull();
    });
  });

  describe('the list of keys', () => {
    it('says there is no key yet', async () => {
      await create(mcpSettingsOf(), []);

      expect(rows().length).toBe(0);
      expect(textOf(field('mcp-keys-empty'))).toContain('No key yet.');
    });

    it('shows name, the end of the key, what it sees, created, last used, expires and the calls of 30 days, and a revoke icon', async () => {
      await create(mcpSettingsOf(), [ACTIVE]);

      const row = rows()[0];
      expect(textOf(cell(row, 'label'))).toBe('Claude Code');
      expect(textOf(cell(row, 'key'))).toBe('…wGwE');
      expect(textOf(cell(row, 'masking'))).toBe('Placeholders');
      expect(row.querySelector('td.masking svg')).toBeNull();
      expect(textOf(cell(row, 'created'))).toBe(formatShortTimestamp(ACTIVE.createdUtc, 'en', Date.now()));
      expect(textOf(cell(row, 'last-used'))).toBe(formatShortTimestamp(ACTIVE.lastUsedUtc, 'en', Date.now()));
      expect(textOf(cell(row, 'expires'))).toBe(formatShortTimestamp(ACTIVE.expiresUtc, 'en', Date.now()));
      expect(textOf(cell(row, 'calls'))).toBe('12');
      expect(row.querySelector('button.revoke')?.getAttribute('aria-label')).toBe('Revoke the key «Claude Code»');
    });

    it('marks a key that sees real data with a warning icon and its text, and says "never" for a key that was not used', async () => {
      await create(mcpSettingsOf(), [UNMASKED]);

      const row = rows()[0];
      expect(textOf(cell(row, 'masking'))).toBe('Real data');
      expect(row.querySelector('td.masking svg')?.getAttribute('data-icon')).toBe('triangle-exclamation');
      expect(row.querySelector('td.masking .unmasked')?.getAttribute('title')).toBe('Warning: this tool sees real names, addresses and phone numbers.');
      expect(textOf(cell(row, 'last-used'))).toBe('never');
    });

    it('shows an expired and a revoked key with their state and without a revoke icon', async () => {
      await create(mcpSettingsOf(), [EXPIRED, REVOKED]);

      expect(textOf(cell(rows()[0], 'label'))).toBe('Old tool Expired');
      expect(textOf(cell(rows()[1], 'label'))).toBe('Lost laptop Revoked');
      expect(host.querySelectorAll('button.revoke').length).toBe(0);
    });
  });

  describe('creating a key', () => {
    it('marks the plus as the next step only while there is no key', async () => {
      await create(mcpSettingsOf(), []);
      expect(field('mcp-key-new').classList.contains('tone-attention')).toBe(true);
    });

    it('does not mark the plus when a key exists', async () => {
      await create();
      expect(field('mcp-key-new').classList.contains('tone-attention')).toBe(false);
    });

    it('opens the dialog with the page services, a static backdrop and the title that names it', async () => {
      await create();
      const { modalOpen } = mockModal(new Promise(() => undefined));

      field('mcp-key-new').click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(McpKeyDialogComponent);
      expect(modalOpen.mock.calls[0][1]).toMatchObject({ ariaLabelledBy: 'mcp-key-title', backdrop: 'static' });
    });

    it('creates through the real dialog: the key stands only in the dialog, the list shows the new key without it, and nothing is left after closing', async () => {
      await create(mcpSettingsOf({ enabled: true }), [ACTIVE]);

      field('mcp-key-new').click();
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(true);
      typeInto(inModal<HTMLInputElement>('#mcp-key-label'), 'Claude Desktop');
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#mcp-key-create').click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: KEYS_URL }).flush(mcpKeyCreatedOf(), { status: 201, statusText: 'Created' });
      await renderAll(fixture);
      http.expectOne({ method: 'GET', url: KEYS_URL }).flush([ACTIVE, mcpKeyOf({ id: 'key-2', label: 'Claude Desktop', displaySuffix: MCP_PLAIN_KEY.slice(-4) })]);
      await renderAll(fixture);

      expect(textOf(inModal('#mcp-key-value'))).toBe(MCP_PLAIN_KEY);
      expect(secretPlacesIn(document.documentElement, MCP_PLAIN_KEY)).toEqual(['code#text']);
      expect(secretPlacesIn(host, MCP_PLAIN_KEY)).toEqual([]);
      expect(rows().length).toBe(2);
      expect(textOf(cell(rows()[1], 'label'))).toBe('Claude Desktop');
      expect(secretPlacesOutsideThePage(MCP_PLAIN_KEY)).toEqual([]);

      inModal<HTMLButtonElement>('#mcp-key-close').click();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(secretPlacesIn(document.documentElement, MCP_PLAIN_KEY)).toEqual([]);
      expect(document.documentElement.outerHTML).not.toContain(MCP_PLAIN_KEY);
    });
  });

  describe('leaving the dialog that creates a key', () => {
    it('keeps it open for Esc and a dismiss while the key is created, and lets them close it after the answer', async () => {
      await create(mcpSettingsOf({ enabled: true }), [ACTIVE]);

      field('mcp-key-new').click();
      await renderAll(fixture);
      typeInto(inModal<HTMLInputElement>('#mcp-key-label'), 'Claude Desktop');
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#mcp-key-create').click();
      await renderAll(fixture);
      const pending = http.expectOne({ method: 'POST', url: KEYS_URL });

      await pressEscapeInModal(fixture);
      TestBed.inject(NgbModal).dismissAll();
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#mcp-key-cancel').disabled).toBe(true);

      pending.flush(mcpKeyCreatedOf(), { status: 201, statusText: 'Created' });
      await renderAll(fixture);
      http.expectOne({ method: 'GET', url: KEYS_URL }).flush([ACTIVE]);
      await renderAll(fixture);
      expect(textOf(inModal('#mcp-key-value'))).toBe(MCP_PLAIN_KEY);

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(document.documentElement.outerHTML).not.toContain(MCP_PLAIN_KEY);
    });
  });

  describe('revoking a key', () => {
    it('asks first, with the name of the key, and sends nothing before the answer', async () => {
      await create();
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'mcp.revoke.title',
        message: 'Revoke the key «Claude Code»? The tool that uses it can no longer read anything. This cannot be undone.',
        confirmKey: 'mcp.revoke.confirm',
      });
      http.expectNone({ method: 'DELETE', url: '/api/mcp/tokens/key-1' });
      expect(host.querySelector<HTMLButtonElement>('button.revoke')?.disabled).toBe(true);
    });

    it('sends nothing when the question is cancelled and allows the next action', async () => {
      await create();
      mockModal(Promise.reject(new Error('dismissed')));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: '/api/mcp/tokens/key-1' });
      expect(host.querySelector<HTMLButtonElement>('button.revoke')?.disabled).toBe(false);
    });

    it('revokes after the confirmation, reloads the list and says so', async () => {
      await create();
      mockModal(Promise.resolve(true));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/mcp/tokens/key-1' }).flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne({ method: 'GET', url: KEYS_URL }).flush([{ ...ACTIVE, state: 'Revoked', revokedUtc: '2026-12-03T11:00:00Z' }]);
      await settle(fixture);

      expect(textOf(cell(rows()[0], 'label'))).toBe('Claude Code Revoked');
      expect(host.querySelectorAll('button.revoke').length).toBe(0);
      expect(toastTexts()).toEqual(['The key is revoked.']);
    });

    it('says a key is gone when the API does not know it, and reloads the list', async () => {
      await create();
      mockModal(Promise.resolve(true));

      host.querySelector<HTMLButtonElement>('button.revoke')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/mcp/tokens/key-1' }).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);
      http.expectOne({ method: 'GET', url: KEYS_URL }).flush([]);
      await settle(fixture);

      expect(textOf(field('mcp-error'))).toBe('This key no longer exists. The list is up to date again.');
      expect(rows().length).toBe(0);
      expect(toastTexts()).toEqual([]);
    });
  });
});
