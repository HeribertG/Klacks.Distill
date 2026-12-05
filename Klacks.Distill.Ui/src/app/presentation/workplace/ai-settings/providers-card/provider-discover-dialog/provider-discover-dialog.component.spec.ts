// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { ProviderCandidateWire } from '../../../../../domain/models/llm/provider-candidate-wire.interface';
import { settle, textOf } from '../../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../../testing/translation.testing';
import { ToastService } from '../../../../toast/toast.service';
import { ProviderDiscoverDialogComponent } from './provider-discover-dialog.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const DISCOVER_URL = '/api/llm/providers/discover';
const PROVIDERS_URL = '/api/llm/providers';

const wireOf = (providerId: string, overrides: Partial<ProviderCandidateWire> = {}): ProviderCandidateWire => ({
  providerId,
  providerName: providerId.toUpperCase(),
  baseUrl: `https://${providerId}.example.org/v1/`,
  apiVersion: null,
  requiresApiKey: true,
  docsUrl: `https://docs.example.org/${providerId}`,
  source: 'Catalog',
  connectivity: 'Reachable',
  ...overrides,
});

describe('ProviderDiscoverDialogComponent', () => {
  let fixture: ComponentFixture<ProviderDiscoverDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [ProviderDiscoverDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        AiSettingsPageService,
        { provide: NgbActiveModal, useValue: activeModal },
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProviderDiscoverDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const discoverRequest = (): TestRequest => http.expectOne({ method: 'POST', url: DISCOVER_URL });
  const openWith = async (candidates: readonly ProviderCandidateWire[] | null): Promise<void> => {
    await open();
    discoverRequest().flush(candidates === null ? { webSearch: 'NotAvailable' } : { webSearch: 'NotAvailable', candidates });
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.candidate'));
  const boxOf = (row: HTMLElement): HTMLInputElement => row.querySelector('input[type="checkbox"]') as HTMLInputElement;
  const choose = async (index: number): Promise<void> => {
    boxOf(rows()[index]).click();
    await settle(fixture);
  };
  const adoptButton = (): HTMLButtonElement => host.querySelector('#provider-discover-adopt') as HTMLButtonElement;
  const cancelButton = (): HTMLButtonElement => host.querySelector('#provider-discover-cancel') as HTMLButtonElement;
  const closeButton = (): HTMLButtonElement | null => host.querySelector('#provider-discover-close');
  const adopt = async (): Promise<void> => {
    adoptButton().click();
    await settle(fixture);
  };
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: PROVIDERS_URL });
  const settleReloads = (): void => {
    http.match({ method: 'GET', url: PROVIDERS_URL }).forEach((request) => request.flush([]));
    http.match({ method: 'GET', url: '/api/llm/models' }).forEach((request) => request.flush([]));
  };
  const resultRows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.result'));
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('loading', () => {
    it('asks the API once when it opens and shows a status that says it is busy, with the title, no list yet', async () => {
      await open();

      const request = discoverRequest();
      expect(request.request.body).toBeNull();
      const status = host.querySelector('[role="status"]') as HTMLElement;
      expect(status.hasAttribute('aria-busy')).toBe(false);
      expect(host.querySelector('.modal-body')?.getAttribute('aria-busy')).toBe('true');
      expect(textOf(status)).toBe('Distill is checking the known providers …');
      expect(textOf(host.querySelector('.modal-title'))).toBe('Discover providers');
      expect(rows().length).toBe(0);
      expect(adoptButton().disabled).toBe(true);
      expect(cancelButton().disabled).toBe(false);
      request.flush({ candidates: [] });
    });

    it('is no longer busy once the answer came', async () => {
      await openWith([wireOf('groq')]);

      const status = host.querySelector('[role="status"]') as HTMLElement;
      expect(host.querySelector('.modal-body')?.getAttribute('aria-busy')).toBe('false');
      expect(textOf(status)).toBe('');
    });

    it('can be cancelled while the list loads, and the request is dropped when the dialog goes', async () => {
      await open();
      const request = discoverRequest();

      cancelButton().click();
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      fixture.destroy();

      expect(request.cancelled).toBe(true);
    });

    it('is not busy while the list loads, so that Esc and the backdrop may close it', async () => {
      await open();

      expect(fixture.componentInstance.busy()).toBe(false);
      discoverRequest().flush({ candidates: [] });
    });
  });

  describe('the list', () => {
    it('shows for each candidate a checkbox, the name, the address and whether a key is needed', async () => {
      await openWith([wireOf('groq'), wireOf('lan', { providerName: 'Local Server', baseUrl: 'http://192.168.0.5:11434/v1/', requiresApiKey: false })]);

      expect(rows().length).toBe(2);
      expect(boxOf(rows()[0]).checked).toBe(false);
      expect(textOf(rows()[0].querySelector('.name'))).toBe('GROQ');
      expect(textOf(rows()[0].querySelector('.address'))).toBe('https://groq.example.org/v1/');
      expect(textOf(rows()[0].querySelector('.key-marker'))).toBe('needs a key');
      expect(textOf(rows()[1].querySelector('.name'))).toBe('Local Server');
      expect(textOf(rows()[1].querySelector('.key-marker'))).toBe('needs no key');
    });

    it('names each checkbox by its provider, so that it can be found by name', async () => {
      await openWith([wireOf('groq')]);

      const label = host.querySelector(`label[for="${boxOf(rows()[0]).id}"]`);
      expect(textOf(label)).toContain('GROQ');
    });

    it('shows the connectivity as an icon and a text, never only a colour', async () => {
      await openWith([
        wireOf('a', { connectivity: 'Reachable' }),
        wireOf('b', { connectivity: 'ReachableNeedsKey' }),
        wireOf('c', { connectivity: 'Unknown' }),
        wireOf('d', { connectivity: 'Unreachable' }),
      ]);

      const texts = rows().map((row) => textOf(row.querySelector('.connectivity')));
      expect(texts).toEqual(['reachable', 'reachable, needs a key', 'answers differently than expected', 'not reachable']);
      const shapes = rows().map((row) => row.querySelector('.connectivity svg')?.getAttribute('data-icon'));
      expect(new Set(shapes).size).toBe(4);
    });

    it('keeps the order of the answer', async () => {
      await openWith([wireOf('z'), wireOf('a'), wireOf('m')]);

      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['Z', 'A', 'M']);
    });

    it('does not let a provider that does not answer be chosen, and says why', async () => {
      await openWith([wireOf('a', { connectivity: 'Unreachable' }), wireOf('b')]);

      const box = boxOf(rows()[0]);
      expect(box.disabled).toBe(true);
      expect(box.getAttribute('title')).toBe('Not reachable: this provider cannot be added now.');
      expect(box.getAttribute('aria-describedby')).toBe(`${box.id}-state`);
      expect(textOf(host.querySelector(`#${box.id}-state`))).toContain('not reachable');
      expect(boxOf(rows()[1]).disabled).toBe(false);
      expect(boxOf(rows()[1]).getAttribute('title')).toBeNull();

      box.click();
      await settle(fixture);
      expect(fixture.componentInstance.selectedCount()).toBe(0);
    });

    it('can choose every other kind of candidate, also one that needs a key or answers strangely', async () => {
      await openWith([wireOf('a', { connectivity: 'ReachableNeedsKey' }), wireOf('b', { connectivity: 'Unknown' })]);

      expect(boxOf(rows()[0]).disabled).toBe(false);
      expect(boxOf(rows()[1]).disabled).toBe(false);
    });

    it('says that all known providers are added when the list is empty, and offers nothing to adopt', async () => {
      await openWith([]);

      expect(textOf(host.querySelector('#provider-discover-empty'))).toBe('All known providers on the list are already added.');
      expect(rows().length).toBe(0);
      expect(adoptButton().disabled).toBe(true);
    });

    it('says the same for an answer without candidates', async () => {
      await openWith(null);

      expect(textOf(host.querySelector('#provider-discover-empty'))).toBe('All known providers on the list are already added.');
    });

    it('does not search the web on its own and shows no web mark or risk text for catalog candidates', async () => {
      await openWith([wireOf('a')]);

      http.expectNone({ method: 'POST', url: DISCOVER_URL });
      expect(host.querySelector('.web-marker')).toBeNull();
      expect(host.querySelector('#provider-discover-web-risk')).toBeNull();
    });
  });

  describe('the documentation link', () => {
    it('is an icon link that opens in a new tab, with a tooltip and an accessible name, only for an https address', async () => {
      await openWith([wireOf('a')]);

      const link = rows()[0].querySelector('a.docs-link') as HTMLAnchorElement;
      expect(link.getAttribute('href')).toBe('https://docs.example.org/a');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Documentation of A (opens in a new tab)');
      expect(link.getAttribute('aria-label')).toBe('Documentation of A (opens in a new tab)');
      expect(textOf(link)).toBe('');
    });

    it.each([
      ['http', 'http://docs.example.org/a'],
      ['javascript', 'javascript:alert(1)'],
      ['data', 'data:text/html,x'],
      ['a missing address', null],
      ['text that is no address', 'docs'],
      ['an empty address', ''],
    ])('shows no link for %s', async (_name, docsUrl) => {
      await openWith([wireOf('a', { docsUrl })]);

      expect(rows()[0].querySelector('a')).toBeNull();
      expect(textOf(rows()[0])).not.toContain('javascript');
    });
  });

  describe('choosing', () => {
    it('counts the chosen providers in the button and enables it from the first one', async () => {
      await openWith([wireOf('a'), wireOf('b'), wireOf('c')]);
      expect(textOf(adoptButton())).toBe('Add selected (0)');
      expect(adoptButton().disabled).toBe(true);

      await choose(0);
      expect(textOf(adoptButton())).toBe('Add selected (1)');
      expect(adoptButton().disabled).toBe(false);

      await choose(2);
      expect(textOf(adoptButton())).toBe('Add selected (2)');

      await choose(0);
      expect(textOf(adoptButton())).toBe('Add selected (1)');
      await choose(2);
      expect(adoptButton().disabled).toBe(true);
    });

    it('sends nothing before the button is pressed', async () => {
      await openWith([wireOf('a')]);

      await choose(0);

      http.expectNone({ method: 'POST', url: PROVIDERS_URL });
    });
  });

  describe('adopting', () => {
    it('creates the chosen providers one after the other, as they are, switched off, without a key', async () => {
      await openWith([wireOf('a'), wireOf('b', { apiVersion: '2023-06-01' }), wireOf('c')]);
      await choose(0);
      await choose(1);

      await adopt();
      const first = createRequest();
      expect(first.request.body).toEqual({
        providerId: 'a',
        providerName: 'A',
        requiresApiKey: true,
        baseUrl: 'https://a.example.org/v1/',
        isEnabled: false,
        priority: 10,
      });
      first.flush(null, NO_CONTENT);
      await settle(fixture);
      const second = createRequest();
      expect(second.request.body).toMatchObject({ providerId: 'b', apiVersion: '2023-06-01', isEnabled: false, priority: 10 });
      for (const body of [first.request.body, second.request.body]) {
        expect(Object.keys(body as object)).not.toContain('apiKey');
      }
      second.flush(null, NO_CONTENT);
      await settle(fixture);
      settleReloads();
    });

    it('shows while it runs that it is busy, and cannot be left or changed', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await adopt();

      const status = host.querySelector('[role="status"]') as HTMLElement;
      expect(host.querySelector('.modal-body')?.getAttribute('aria-busy')).toBe('true');
      expect(textOf(status)).toBe('Distill is adding the providers …');
      expect(fixture.componentInstance.busy()).toBe(true);
      expect(cancelButton().disabled).toBe(true);
      expect(adoptButton().disabled).toBe(true);
      expect(boxOf(rows()[1]).disabled).toBe(true);
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);
      settleReloads();
    });

    it('sends only one series when the button is pressed twice', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await choose(1);

      adoptButton().click();
      adoptButton().click();
      fixture.componentInstance.adopt();
      await settle(fixture);

      const first = createRequest();
      http.expectNone({ method: 'POST', url: PROVIDERS_URL });
      first.flush(null, NO_CONTENT);
      await settle(fixture);
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectNone({ method: 'POST', url: PROVIDERS_URL });
      settleReloads();
    });

    it('lists what was created, tells to open the new providers, thanks with a toast, closes by button and reloads once', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await choose(1);

      await adopt();
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);

      expect(resultRows().map((row) => [textOf(row.querySelector('.name')), textOf(row.querySelector('.result-text'))])).toEqual([
        ['A', 'added'],
        ['B', 'added'],
      ]);
      expect(resultRows().every((row) => row.classList.contains('is-created'))).toBe(true);
      expect(rows().length).toBe(0);
      expect(textOf(host.querySelector('#provider-discover-hint'))).toBe(
        'The new providers are switched off. Open each one with the pencil, enter the key and switch it on.',
      );
      expect(toastTexts()).toEqual(['Providers added: 2.']);
      expect(textOf(host.querySelector('[role="status"]'))).toBe('Providers added: 2.');
      expect(host.querySelector('.modal-body')?.getAttribute('aria-busy')).toBe('false');
      expect(closeButton()).not.toBeNull();
      expect(document.activeElement).toBe(closeButton());
      expect(adoptButton()).toBeNull();
      expect(http.match({ method: 'GET', url: PROVIDERS_URL }).length).toBe(1);
      expect(http.match({ method: 'GET', url: '/api/llm/models' }).length).toBe(1);

      closeButton()?.click();
      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('goes on after a 409 and an error in the middle, and shows each result', async () => {
      await openWith([wireOf('a'), wireOf('b'), wireOf('c'), wireOf('d')]);
      for (const index of [0, 1, 2, 3]) {
        await choose(index);
      }

      await adopt();
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);
      createRequest().flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      createRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);

      expect(resultRows().map((row) => [textOf(row.querySelector('.name')), textOf(row.querySelector('.result-text'))])).toEqual([
        ['A', 'added'],
        ['B', 'already exists'],
        ['C', 'That did not work. Please try again.'],
        ['D', 'added'],
      ]);
      expect(resultRows()[2].classList.contains('is-failed')).toBe(true);
      expect(resultRows()[1].classList.contains('is-created')).toBe(false);
      expect(toastTexts()).toEqual(['Providers added: 2.']);
      expect(http.match({ method: 'GET', url: PROVIDERS_URL }).length).toBe(1);
      settleReloads();
    });

    it('names a 400 by its field and a missing answer as "not reachable"', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await choose(1);

      await adopt();
      createRequest().flush({ errors: { BaseUrl: ['Server text'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);
      createRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      const texts = resultRows().map((row) => textOf(row.querySelector('.result-text')));
      expect(texts[0]).toContain('The address must start with https://');
      expect(texts[0]).not.toContain('Server text');
      expect(texts[1]).toContain('Distill does not answer');
    });

    it('stops at the first request the API does not answer and lists the rest as not tried, without sending them', async () => {
      await openWith([wireOf('a'), wireOf('b'), wireOf('c')]);
      for (const index of [0, 1, 2]) {
        await choose(index);
      }

      await adopt();
      createRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      http.expectNone({ method: 'POST', url: PROVIDERS_URL });
      expect(resultRows().map((row) => [textOf(row.querySelector('.name')), textOf(row.querySelector('.result-text'))])).toEqual([
        ['A', 'Distill does not answer. Is the program still running (the start-distill.ps1 window)?'],
        ['B', 'not tried, Distill does not answer'],
        ['C', 'not tried, Distill does not answer'],
      ]);
      expect(resultRows()[0].classList.contains('is-failed')).toBe(true);
      expect(resultRows()[1].classList.contains('is-failed')).toBe(false);
      expect(textOf(host.querySelector('[role="status"]'))).toBe('Providers added: 0.');
      expect(toastTexts()).toEqual([]);
      expect(closeButton()).not.toBeNull();
      http.expectNone({ method: 'GET', url: PROVIDERS_URL });
    });

    it('shows no hint, no toast and does not reload when nothing was created', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await choose(1);

      await adopt();
      createRequest().flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      createRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(host.querySelector('#provider-discover-hint')).toBeNull();
      expect(toastTexts()).toEqual([]);
      expect(resultRows().length).toBe(2);
      expect(closeButton()).not.toBeNull();
      http.expectNone({ method: 'GET', url: PROVIDERS_URL });
    });

    it('never sends an unreachable provider, not even when it was chosen by hand', async () => {
      await openWith([wireOf('a', { connectivity: 'Unreachable' }), wireOf('b')]);
      fixture.componentInstance.toggle(fixture.componentInstance.candidates()[0], true);
      await choose(1);

      await adopt();

      expect(createRequest().request.body).toMatchObject({ providerId: 'b' });
      http.expectNone({ method: 'POST', url: PROVIDERS_URL });
    });

    it('never shows a key anywhere', async () => {
      await openWith([wireOf('a')]);
      await choose(0);
      await adopt();
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);
      settleReloads();

      expect(host.querySelector('input[type="password"]')).toBeNull();
      expect(host.querySelector('input[type="text"]')).toBeNull();
    });
  });

  describe('the end of the session', () => {
    it('closes without a text when the list is refused with 401', async () => {
      await open();

      discoverRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(alertText()).toBe('');
      expect(toastTexts()).toEqual([]);
    });

    it('closes without a text or a toast and sends no further request when a creation is refused with 401', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await choose(1);

      await adopt();
      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(toastTexts()).toEqual([]);
      expect(alertText()).toBe('');
      http.expectNone({ method: 'POST', url: PROVIDERS_URL });
      http.expectNone({ method: 'GET', url: PROVIDERS_URL });
    });

    it('shows no toast and sends no further request when the dialog is destroyed during the creating', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(0);
      await choose(1);
      await adopt();
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);

      fixture.destroy();

      expect(toastTexts()).toEqual([]);
      expect(http.match({ method: 'POST', url: PROVIDERS_URL }).filter((request) => !request.cancelled).length).toBe(0);
      expect(http.match({ method: 'GET', url: PROVIDERS_URL }).length).toBe(1);
      settleReloads();
    });
  });

  describe('the web search', () => {
    const searchButton = (): HTMLButtonElement => host.querySelector('#provider-discover-search') as HTMLButtonElement;
    const statusText = (): string => textOf(host.querySelector('[role="status"]'));
    const search = async (): Promise<TestRequest> => {
      searchButton().click();
      await settle(fixture);
      return discoverRequest();
    };
    const answer = async (request: TestRequest, webSearch: string, candidates: readonly ProviderCandidateWire[]): Promise<void> => {
      request.flush({ webSearch, candidates, webSearchTokensCharged: 100 });
      await settle(fixture);
    };
    const webWire = (providerId: string): ProviderCandidateWire => wireOf(providerId, { source: 'Web' });

    it('is an icon command with a tooltip and an accessible name, disabled while the list loads', async () => {
      await open();

      expect(searchButton().disabled).toBe(true);
      discoverRequest().flush({ webSearch: 'NotAvailable', candidates: [] });
      await settle(fixture);

      expect(searchButton().disabled).toBe(false);
      expect(searchButton().classList.contains('icon-command')).toBe(true);
      expect(searchButton().getAttribute('title')).toBe('Search the web for more providers');
      expect(searchButton().getAttribute('aria-label')).toBe('Search the web for more providers');
      expect(searchButton().querySelector('svg')).not.toBeNull();
      expect(textOf(searchButton())).toBe('');
    });

    it('sends { webSearch: true } only on a click, once also when clicked twice', async () => {
      await openWith([wireOf('a')]);

      const request = await search();
      searchButton().click();
      fixture.componentInstance.searchWeb();
      await settle(fixture);

      expect(request.request.body).toEqual({ webSearch: true });
      http.expectNone({ method: 'POST', url: DISCOVER_URL });
      await answer(request, 'Done', [wireOf('a')]);
    });

    it('is busy while it searches, says it can take a minute, and the dialog stays closable', async () => {
      await openWith([wireOf('a')]);
      await choose(0);

      const request = await search();

      expect(statusText()).toBe('Distill is searching the web … this can take up to a minute.');
      expect(searchButton().disabled).toBe(true);
      expect(searchButton().getAttribute('aria-busy')).toBe('true');
      expect(host.querySelector('.modal-body')?.getAttribute('aria-busy')).toBe('true');
      expect(adoptButton().disabled).toBe(true);
      expect(cancelButton().disabled).toBe(false);
      expect(fixture.componentInstance.busy()).toBe(false);

      cancelButton().click();
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      fixture.destroy();
      expect(request.cancelled).toBe(true);
    });

    it('adds the web candidates after the catalog ones without duplicates and keeps the choices', async () => {
      await openWith([wireOf('a'), wireOf('b')]);
      await choose(1);

      await answer(await search(), 'Done', [wireOf('a'), wireOf('b'), webWire('web-x'), webWire('web-y')]);

      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['A', 'B', 'WEB-X', 'WEB-Y']);
      expect(boxOf(rows()[1]).checked).toBe(true);
      expect(fixture.componentInstance.selectedCount()).toBe(1);
      expect(statusText()).toBe('New providers from the web: 2. They are at the end of the list.');
      expect(searchButton().disabled).toBe(false);
      expect(searchButton().getAttribute('aria-busy')).toBe('false');
    });

    it('marks each web candidate as unverified and shows the risk sentence openly', async () => {
      await openWith([wireOf('a')]);

      await answer(await search(), 'Done', [wireOf('a'), webWire('web-x')]);

      expect(rows()[0].querySelector('.web-marker')).toBeNull();
      const box = boxOf(rows()[1]);
      expect(textOf(host.querySelector(`#${box.id}-state .web-marker`))).toBe('From the web – unverified');
      expect(rows()[1].classList.contains('is-web')).toBe(true);
      const risk = host.querySelector('#provider-discover-web-risk') as HTMLElement;
      expect(textOf(risk)).toBe(
        "Providers from the web are unverified: a found address can be fake. Check the host and only enter a key you created on the provider's own website.",
      );
      expect(risk.closest('details')).toBeNull();
    });

    it('shows the search command and web candidates also when the catalog list was empty', async () => {
      await openWith([]);

      await answer(await search(), 'Done', [webWire('web-x')]);

      expect(rows().length).toBe(1);
      expect(host.querySelector('#provider-discover-empty')).toBeNull();
      expect(host.querySelector('#provider-discover-web-risk')).not.toBeNull();
    });

    it('imports a web candidate like any other: switched off, without a key', async () => {
      await openWith([]);
      await answer(await search(), 'Done', [webWire('web-x')]);
      await choose(0);

      await adopt();

      const request = createRequest();
      expect(request.request.body).toMatchObject({ providerId: 'web-x', isEnabled: false });
      expect(Object.keys(request.request.body as object)).not.toContain('apiKey');
      request.flush(null, NO_CONTENT);
      await settle(fixture);
      settleReloads();
    });

    it.each([
      ['Done', 'The web search found nothing new.'],
      ['SkippedBudget', 'No web search: the daily limit of 3 searches or the token budget of the day is reached.'],
      [
        'NotConfigured',
        'The web search only works when your default model is from a provider whose web search Distill supports (today: DeepSeek, Anthropic), and that provider is switched on and has a key.',
      ],
      ['Failed', 'The web search did not work. The known providers stay on the list.'],
      ['NotAvailable', 'The web search did not work. The known providers stay on the list.'],
    ])('says in plain words what became of the search: %s', async (webSearch, text) => {
      await openWith([wireOf('a'), webWire('web-x')]);

      await answer(await search(), webSearch, [wireOf('a'), webWire('web-x')]);

      expect(statusText()).toBe(text);
      expect(rows().length).toBe(2);
      expect(searchButton().disabled).toBe(false);
    });

    it('keeps the list and says that a search or model update already runs on a 409', async () => {
      await openWith([wireOf('a')]);
      await choose(0);

      (await search()).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(alertText()).toBe('A search or a model update is already running. Try again in a moment.');
      expect(rows().length).toBe(1);
      expect(boxOf(rows()[0]).checked).toBe(true);
      expect(searchButton().disabled).toBe(false);
    });

    it('clears the 409 text when a later search answers', async () => {
      await openWith([wireOf('a')]);
      (await search()).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      await answer(await search(), 'Done', [wireOf('a')]);

      expect(alertText()).toBe('');
    });

    it('closes without a text when the search is refused with 401', async () => {
      await openWith([wireOf('a')]);

      (await search()).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(alertText()).toBe('');
    });

    it('cannot search while the chosen providers are created, and is gone once they are', async () => {
      await openWith([wireOf('a')]);
      await choose(0);
      await adopt();

      expect(searchButton().disabled).toBe(true);
      createRequest().flush(null, NO_CONTENT);
      await settle(fixture);

      expect(host.querySelector('#provider-discover-search')).toBeNull();
      settleReloads();
    });
  });

  describe('a failing list', () => {
    it.each([
      [500, 'That did not work. Please try again.'],
      [0, 'Distill does not answer'],
    ])('says what is wrong for the status %s and offers no list', async (status, text) => {
      await open();

      if (status === 0) {
        discoverRequest().error(new ProgressEvent('error'));
      } else {
        discoverRequest().flush(null, { status, statusText: 'x' });
      }
      await settle(fixture);

      expect(alertText()).toContain(text);
      expect(rows().length).toBe(0);
      expect(host.querySelector('#provider-discover-empty')).toBeNull();
      expect(adoptButton().disabled).toBe(true);
      expect(host.querySelector('.modal-body')?.getAttribute('aria-busy')).toBe('false');
    });
  });
});
