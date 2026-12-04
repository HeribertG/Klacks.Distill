// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { McpSettingsPageService } from '../../../application/mcp/mcp-settings-page.service';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { MCP_PLAIN_KEY, mcpKeyCreatedOf, mcpKeyOf } from '../../../testing/mcp.testing';
import { secretPlacesIn, secretPlacesOutsideThePage } from '../../../testing/secret-leak.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { McpKeyDialogComponent } from './mcp-key-dialog.component';

const KEYS_URL = '/api/mcp/tokens';
const LONG_LABEL = 'x'.repeat(61);

describe('McpKeyDialogComponent', () => {
  let fixture: ComponentFixture<McpKeyDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let consoleSpies: ReturnType<typeof vi.spyOn>[];
  let clipboard: { writeText: ReturnType<typeof vi.fn>; write: ReturnType<typeof vi.fn> };

  const open = async (): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [McpKeyDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), McpSettingsPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(McpKeyDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement = HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const has = (selector: string): boolean => host.querySelector(selector) !== null;
  const click = async (selector: string): Promise<void> => {
    el(selector).click();
    await settle(fixture);
  };
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const createDisabled = (): boolean => el<HTMLButtonElement>('#mcp-key-create').disabled;
  const createKey = async (body = mcpKeyCreatedOf()): Promise<void> => {
    await type('#mcp-key-label', 'Claude Desktop');
    await click('#mcp-key-create');
    http.expectOne({ method: 'POST', url: KEYS_URL }).flush(body, { status: 201, statusText: 'Created' });
    await settle(fixture);
  };
  const answerList = async (): Promise<void> => {
    http.match({ method: 'GET', url: KEYS_URL }).forEach((request) => request.flush([mcpKeyOf()]));
    await settle(fixture);
  };

  beforeEach(() => {
    consoleSpies = (['log', 'info', 'warn', 'error', 'debug', 'trace'] as const).map((method) => vi.spyOn(console, method));
    clipboard = { writeText: vi.fn().mockResolvedValue(undefined), write: vi.fn() };
    Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
  });

  afterEach(() => {
    try {
      http.match({ method: 'GET', url: KEYS_URL }).forEach((request) => request.flush([]));
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      vi.restoreAllMocks();
    }
  });

  describe('the form', () => {
    it('asks for a name and for what the tool sees, with placeholders chosen, the limit of searching said and the lifetime named', async () => {
      await open();

      expect(textOf(el('#mcp-key-title'))).toBe('Create a key');
      expect(el<HTMLInputElement>('#mcp-key-label').getAttribute('maxlength')).toBe('60');
      expect(el<HTMLInputElement>('#mcp-key-masking-masked').checked).toBe(true);
      expect(el<HTMLInputElement>('#mcp-key-masking-unmasked').checked).toBe(false);
      expect(has('#mcp-key-unmasked-warning')).toBe(false);
      expect(textOf(host)).toContain('A tool that already knows a name can search for it. Masking protects against casual reading');
      expect(textOf(host)).toContain('The key works for 90 days. At most 10 keys can be active at the same time.');
      expect(host.querySelectorAll('button:not(.icon-command):not(.explanation-toggle), a[href]').length).toBe(0);
    });

    it('needs a name of 1 to 60 characters and sends nothing without one', async () => {
      await open();

      expect(createDisabled()).toBe(true);
      await type('#mcp-key-label', '   ');
      expect(createDisabled()).toBe(true);
      await type('#mcp-key-label', LONG_LABEL);
      expect(createDisabled()).toBe(true);
      el<HTMLFormElement>('#mcp-key-form').dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);

      http.expectNone(KEYS_URL);
      await type('#mcp-key-label', 'Claude Code');
      expect(createDisabled()).toBe(false);
    });

    it('warns when real data is chosen and needs an explicit confirmation, which choosing placeholders again takes back', async () => {
      await open();
      await type('#mcp-key-label', 'Claude Code');

      await click('#mcp-key-masking-unmasked');
      expect(textOf(el('#mcp-key-unmasked-warning'))).toContain('This tool sees real names, addresses and phone numbers.');
      expect(createDisabled()).toBe(true);
      await click('#mcp-key-understood');
      expect(createDisabled()).toBe(false);

      await click('#mcp-key-masking-masked');
      expect(has('#mcp-key-unmasked-warning')).toBe(false);
      expect(createDisabled()).toBe(false);
      await click('#mcp-key-masking-unmasked');
      expect(el<HTMLInputElement>('#mcp-key-understood').checked).toBe(false);
      expect(createDisabled()).toBe(true);
    });

    it('sends the trimmed name with placeholders by default, once, and shows no key while the answer is open', async () => {
      await open();
      await type('#mcp-key-label', '  Claude Desktop  ');
      await click('#mcp-key-create');
      await click('#mcp-key-create');

      const post = http.expectOne({ method: 'POST', url: KEYS_URL });
      expect(post.request.body).toEqual({ label: 'Claude Desktop', masking: 'Masked' });
      expect(fixture.componentInstance.busy()).toBe(true);
      expect(createDisabled()).toBe(true);
      expect(has('#mcp-key-value')).toBe(false);
      post.flush(mcpKeyCreatedOf());
    });

    it('sends real data only after the confirmation', async () => {
      await open();
      await type('#mcp-key-label', 'Claude Code');
      await click('#mcp-key-masking-unmasked');
      await click('#mcp-key-understood');
      await click('#mcp-key-create');

      expect(http.expectOne({ method: 'POST', url: KEYS_URL }).request.body).toEqual({ label: 'Claude Code', masking: 'Unmasked' });
    });
  });

  describe('a refusal', () => {
    it.each([
      [409, { result: 'TooManyTokens' }, '10 keys are already active. Revoke one first.'],
      [400, { result: 'LabelInvalid' }, 'The name must be 1 to 60 characters long and contain no control characters.'],
      [500, null, 'That did not work. Please try again.'],
    ])('says it in words (%i), keeps the form and the name, and shows no key', async (status, body, text) => {
      await open();
      await type('#mcp-key-label', 'Claude Code');
      await click('#mcp-key-create');
      http.expectOne({ method: 'POST', url: KEYS_URL }).flush(body, { status, statusText: 'Refused' });
      await settle(fixture);

      expect(textOf(el('#mcp-key-error'))).toBe(text);
      expect(el<HTMLInputElement>('#mcp-key-label').value).toBe('Claude Code');
      expect(has('#mcp-key-form')).toBe(true);
      expect(has('#mcp-key-value')).toBe(false);
      expect(fixture.componentInstance.plainKey()).toBeNull();
      expect(fixture.componentInstance.busy()).toBe(false);
    });

    it('says nothing when the session ended: the sign-in page takes over', async () => {
      await open();
      await type('#mcp-key-label', 'Claude Code');
      await click('#mcp-key-create');
      http.expectOne({ method: 'POST', url: KEYS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(textOf(el('#mcp-key-error'))).toBe('');
      expect(fixture.componentInstance.plainKey()).toBeNull();
    });
  });

  describe('the one-time key', () => {
    it('shows the key once as the text of one element and nowhere else in the page, the title, the address, the storage or the console', async () => {
      await open();
      await createKey();

      expect(textOf(el('#mcp-key-value'))).toBe(MCP_PLAIN_KEY);
      expect(secretPlacesIn(host, MCP_PLAIN_KEY)).toEqual(['code#text']);
      expect(secretPlacesIn(document.documentElement, MCP_PLAIN_KEY)).toEqual(['code#text']);
      expect(secretPlacesOutsideThePage(MCP_PLAIN_KEY)).toEqual([]);
      expect(textOf(host)).toContain('This key is shown only now and never again.');
      expect(has('#mcp-key-form')).toBe(false);
      expect(clipboard.writeText).not.toHaveBeenCalled();
      expect(clipboard.write).not.toHaveBeenCalled();
      consoleSpies.forEach((spy) => expect(spy).not.toHaveBeenCalled());
    });

    it('names the commands without the key: the copy icon and the close icon have a fixed label', async () => {
      await open();
      await createKey();

      expect(el('#mcp-key-copy').getAttribute('aria-label')).toBe('Copy the key');
      expect(el('#mcp-key-copy').getAttribute('title')).toBe('Copy the key');
      expect(el('#mcp-key-close').getAttribute('aria-label')).toBe('Close');
      expect(el('#mcp-key-value').hasAttribute('aria-label')).toBe(false);
      expect(el('#mcp-key-value').hasAttribute('title')).toBe(false);
    });

    it('copies the key only when the copy icon is clicked, and says whether it worked', async () => {
      await open();
      await createKey();
      expect(clipboard.writeText).not.toHaveBeenCalled();

      await click('#mcp-key-copy');

      expect(clipboard.writeText).toHaveBeenCalledTimes(1);
      expect(clipboard.writeText).toHaveBeenCalledWith(MCP_PLAIN_KEY);
      expect(textOf(el('#mcp-key-copy-status'))).toBe('The key is copied.');
      expect(secretPlacesIn(host, MCP_PLAIN_KEY)).toEqual(['code#text']);
    });

    it('says so when the clipboard refuses, and never reports a copy that did not happen', async () => {
      await open();
      await createKey();
      clipboard.writeText.mockRejectedValue(new Error('denied'));

      await click('#mcp-key-copy');
      await settle(fixture);

      expect(textOf(el('#mcp-key-copy-status'))).toBe('The key could not be copied. Select it and press Ctrl+C.');
    });

    it('keeps showing only that one element when the list reloads', async () => {
      await open();
      await createKey();
      await answerList();

      expect(secretPlacesIn(document.documentElement, MCP_PLAIN_KEY)).toEqual(['code#text']);
    });

    it('drops the key from the signal and the page when the dialog is closed, and hands it to nobody', async () => {
      await open();
      await createKey();

      await click('#mcp-key-close');

      expect(fixture.componentInstance.plainKey()).toBeNull();
      expect(has('#mcp-key-value')).toBe(false);
      expect(host.innerHTML).not.toContain(MCP_PLAIN_KEY);
      expect(secretPlacesIn(document.documentElement, MCP_PLAIN_KEY)).toEqual([]);
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(secretPlacesOutsideThePage(MCP_PLAIN_KEY)).toEqual([]);
    });

    it('drops the key when the dialog is destroyed without a click (Esc, the end of the page)', async () => {
      await open();
      await createKey();
      const dialog = fixture.componentInstance;
      expect(dialog.plainKey()).toBe(MCP_PLAIN_KEY);

      fixture.destroy();

      expect(dialog.plainKey()).toBeNull();
    });

    it('does not keep the key in a second dialog opened after the first one', async () => {
      await open();
      await createKey();
      fixture.destroy();

      const second = TestBed.createComponent(McpKeyDialogComponent);
      await settle(second);

      expect(second.componentInstance.plainKey()).toBeNull();
      expect(secretPlacesIn(second.nativeElement as HTMLElement, MCP_PLAIN_KEY)).toEqual([]);
    });
  });
});
