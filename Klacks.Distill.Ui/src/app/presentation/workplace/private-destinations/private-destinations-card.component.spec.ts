// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PrivateDestinationCandidate } from '../../../domain/models/private-destinations/private-destination-candidate.interface';
import { PrivateDestinations } from '../../../domain/models/private-destinations/private-destinations.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { PrivateDestinationsCardComponent } from './private-destinations-card.component';

const URL = '/api/private-destinations';
const RESOLVE_URL = '/api/private-destinations/resolve';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const OTHER_ID = '0b1f2e3d-4c5a-4c55-9a7e-6f1c2b8e1d2a';
const THIRD_ID = '9a7e6f1c-2b8e-4c55-1d2a-0b1f2e3d4c5a';
const LIST: PrivateDestinations = {
  internetMode: true,
  locked: false,
  maxEntries: 20,
  entries: [
    { id: ID, network: '192.168.1.20', port: 993, note: 'Office mail server' },
    { id: OTHER_ID, network: '::1', port: 11434, note: null },
    { id: THIRD_ID, network: '10.0.0.0/8', port: null, note: null },
  ],
};
const CANDIDATES: readonly PrivateDestinationCandidate[] = [
  { network: '192.168.1.20', state: 'Approvable' },
  { network: '127.0.0.1', state: 'ApprovableWithPort' },
  { network: '203.0.113.5', state: 'NotPrivate' },
  { network: '169.254.169.254', state: 'NeverApprovable' },
];
const OK = { status: 200, statusText: 'OK' };
const CREATED = { status: 201, statusText: 'Created' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const BAD_REQUEST = { status: 400, statusText: 'Bad Request' };
const CONFLICT = { status: 409, statusText: 'Conflict' };
const FORBIDDEN = { status: 403, statusText: 'Forbidden' };
const LOCK = { title: 'providerSettingsLocked' };
const BAD_PORTS = ['993-', '99e', '0', '65536'];

describe('PrivateDestinationsCardComponent', () => {
  let fixture: ComponentFixture<PrivateDestinationsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const render = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [PrivateDestinationsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PrivateDestinationsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const create = async (list: PrivateDestinations | null = LIST): Promise<void> => {
    await render();
    if (list === null) {
      http.expectOne(URL).flush(null, { status: 500, statusText: 'x' });
    } else {
      http.expectOne(URL).flush(list);
    }
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.entry-row'));
  const found = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.candidate-row'));
  const approveOf = (row: HTMLElement): HTMLButtonElement | null => row.querySelector<HTMLButtonElement>('.candidate-approve');
  const toastTexts = (): unknown[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const type = async (id: string, value: string): Promise<void> => {
    const input = field<HTMLInputElement>(id);
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle(fixture);
  };
  const write = (method: string): TestRequest => http.expectOne((request) => request.method === method);
  const answer = async (request: TestRequest, body: object | null, init: { status: number; statusText: string }): Promise<void> => {
    request.flush(body, init);
    await settle(fixture);
  };
  const reload = async (list: PrivateDestinations = LIST): Promise<void> => {
    http.expectOne((request) => request.method === 'GET' && request.url === URL).flush(list);
    await settle(fixture);
  };
  const press = async (id: string, key: string): Promise<void> => {
    field(id).dispatchEvent(new KeyboardEvent('keydown', { key }));
    await settle(fixture);
  };
  const check = async (text: string, candidates: readonly PrivateDestinationCandidate[] = CANDIDATES): Promise<void> => {
    await type('private-destinations-destination', text);
    await click(field('private-destinations-check'));
    await answer(write('POST'), { candidates }, OK);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('has the title, the intro and the entries, each with its port and its note', async () => {
      await create();

      expect(textOf(host.querySelector('h3#private-destinations-title'))).toBe('Approved private destinations');
      expect(textOf(field('private-destinations-intro'))).toContain('never a server name');
      expect(rows().map((row) => [textOf(row.querySelector('.entry-destination')), textOf(row.querySelector('.entry-note'))])).toEqual([
        ['192.168.1.20:993', 'Office mail server'],
        ['[::1]:11434', ''],
        ['10.0.0.0/8', ''],
      ]);
    });

    it('has the three fields with their labels and limits, no form element and no select', async () => {
      await create();

      const labels = ['private-destinations-destination', 'private-destinations-port', 'private-destinations-note'].map((id) => textOf(host.querySelector(`label[for="${id}"]`)));
      expect(labels).toEqual(['Address, network or server name', 'Port', 'Note']);
      expect(field<HTMLInputElement>('private-destinations-destination').maxLength).toBe(255);
      expect(field<HTMLInputElement>('private-destinations-note').maxLength).toBe(100);
      expect(field<HTMLInputElement>('private-destinations-port').type).toBe('text');
      expect(field('private-destinations-port').getAttribute('inputmode')).toBe('numeric');
      expect(field<HTMLInputElement>('private-destinations-port').maxLength).toBe(5);
      expect(field('private-destinations-port').getAttribute('aria-invalid')).toBeNull();
      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('select')).toBeNull();
      expect(host.querySelector('button[type="submit"]')).toBeNull();
    });

    it('offers the commands as icons with a tooltip and an accessible name', async () => {
      await create();

      const commands = [
        field<HTMLButtonElement>('private-destinations-check'),
        rows()[0].querySelector<HTMLButtonElement>('.entry-edit'),
        rows()[0].querySelector<HTMLButtonElement>('.entry-remove'),
      ];
      const names = ['Check', 'Change port and note for 192.168.1.20:993', 'Remove the approval for 192.168.1.20:993'];
      expect(commands.map((button) => button?.getAttribute('aria-label'))).toEqual(names);
      expect(commands.map((button) => button?.getAttribute('title'))).toEqual(names);
      for (const button of commands) {
        expect(button?.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('shows only a note on the own computer: no fields, no list', async () => {
      await create({ ...LIST, internetMode: false });

      expect(textOf(field('private-destinations-local-mode'))).toBe('On your own computer Distill connects to every address. Nothing needs approval here.');
      expect(textOf(field('private-destinations-intro'))).toContain('never a server name');
      expect(field('private-destinations-form')).toBeNull();
      expect(field('private-destinations-list')).toBeNull();
      expect(field('private-destinations-empty')).toBeNull();
    });

    it('shows the list read only with a note while the IT locked it', async () => {
      await create({ ...LIST, locked: true });

      expect(textOf(field('private-destinations-locked'))).toBe("Your company's IT has set the approved private destinations. You can see them here but not change them.");
      expect(rows().length).toBe(3);
      expect(field('private-destinations-form')).toBeNull();
      expect(host.querySelector('.entry-edit')).toBeNull();
      expect(host.querySelector('.entry-remove')).toBeNull();
    });

    it('says that nothing is approved yet and keeps the fields', async () => {
      await create({ ...LIST, entries: [] });

      expect(textOf(field('private-destinations-empty'))).toBe('Nothing approved yet.');
      expect(field('private-destinations-list')).toBeNull();
      expect(field('private-destinations-form')).not.toBeNull();
      expect(field('private-destinations-local-mode')).toBeNull();
      expect(field('private-destinations-locked')).toBeNull();
    });

    it('shows a load error with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('private-destinations-load-error'))).toBe('That did not work. Please try again.');
      expect(field('private-destinations-form')).toBeNull();

      await click(field('private-destinations-reload'));
      await reload();

      expect(field('private-destinations-load-error')).toBeNull();
      expect(rows().length).toBe(3);
    });

    it('shows the loading state in a live region', async () => {
      await render();

      const state = host.querySelector('.load-state');
      expect(state?.getAttribute('role')).toBe('status');
      expect(textOf(state)).toBe('Loading …');
      http.expectOne(URL).flush(LIST);
    });
  });

  describe('checking a text', () => {
    it('sends the trimmed text and lists what it leads to, with the command to approve only where it can be approved', async () => {
      await create();

      await type('private-destinations-destination', '  mail.office.example ');
      await click(field('private-destinations-check'));

      const post = write('POST');
      expect(post.request.url).toBe(RESOLVE_URL);
      expect(post.request.body).toEqual({ destination: 'mail.office.example' });
      expect(field<HTMLButtonElement>('private-destinations-check').disabled).toBe(true);

      await answer(post, { candidates: CANDIDATES }, OK);

      expect(field<HTMLButtonElement>('private-destinations-check').disabled).toBe(false);
      expect(found().map((row) => [textOf(row.querySelector('.candidate-network')), textOf(row.querySelector('.candidate-state')), approveOf(row) !== null])).toEqual([
        ['192.168.1.20', 'Address in a private network. You can approve it.', true],
        ['127.0.0.1', 'This is an address of the server itself. Enter a port, then you can approve it.', false],
        ['203.0.113.5', 'This address is on the internet. It needs no approval.', false],
        ['169.254.169.254', 'This address cannot be approved.', false],
      ]);
      expect(approveOf(found()[0])?.getAttribute('aria-label')).toBe('Approve 192.168.1.20');
      expect(approveOf(found()[0])?.getAttribute('title')).toBe('Approve 192.168.1.20');
      expect(toastTexts()).toEqual([]);
    });

    it('offers to approve an address of the server itself once a port is entered', async () => {
      await create();
      await check('localhost', [{ network: '127.0.0.1', state: 'ApprovableWithPort' }]);
      expect(approveOf(found()[0])).toBeNull();

      await type('private-destinations-port', '11434');

      expect(textOf(found()[0].querySelector('.candidate-state'))).toBe('Address of the server itself. You can approve it with the port.');
      expect(approveOf(found()[0])).not.toBeNull();

      await type('private-destinations-port', '70000');
      await click(approveOf(found()[0]) as HTMLElement);

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('private-destinations-port-error'))).toBe('The port must be a number from 1 to 65535.');
    });

    it('names every approve command after its address', async () => {
      await create();
      await check('office.example', [
        { network: '192.168.1.20', state: 'Approvable' },
        { network: '192.168.1.21', state: 'Approvable' },
      ]);

      expect(found().map((row) => approveOf(row)?.getAttribute('aria-label'))).toEqual(['Approve 192.168.1.20', 'Approve 192.168.1.21']);
    });

    it('checks with Enter only in the field of the text, not in the port or the note, and keeps the result', async () => {
      await create();
      await check('192.168.1.20');

      await type('private-destinations-port', '993');
      await press('private-destinations-port', 'Enter');
      await type('private-destinations-note', 'Office mail server');
      await press('private-destinations-note', 'Enter');

      http.expectNone((request) => request.method === 'POST');
      expect(found().length).toBe(4);
    });

    it('keeps an open editor with its typed values when the text to check is empty', async () => {
      await create();
      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      await type('private-destinations-edit-port', '143');

      await click(field('private-destinations-check'));

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('private-destinations-destination-error'))).toBe('Enter an address, a network or a server name.');
      expect(field('private-destinations-editor')).not.toBeNull();
      expect(field<HTMLInputElement>('private-destinations-edit-port').value).toBe('143');
    });

    it('says that a name leads to no address', async () => {
      await create();
      await check('unknown.example', []);

      expect(textOf(field('private-destinations-no-candidates'))).toBe('No address found for this name.');
      expect(found()).toEqual([]);
    });

    it('checks with Enter', async () => {
      await create();

      await type('private-destinations-destination', '192.168.1.20');
      field('private-destinations-destination').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle(fixture);

      const post = write('POST');
      expect(post.request.url).toBe(RESOLVE_URL);
      await answer(post, { candidates: [] }, OK);
    });

    it('refuses an empty text without a request', async () => {
      await create();

      await type('private-destinations-destination', '   ');
      await click(field('private-destinations-check'));

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('private-destinations-destination-error'))).toBe('Enter an address, a network or a server name.');
      expect(field('private-destinations-destination').getAttribute('aria-invalid')).toBe('true');
    });

    it('shows a text the API does not take at the field and lists nothing', async () => {
      await create();

      await type('private-destinations-destination', 'not an address');
      await click(field('private-destinations-check'));
      await answer(write('POST'), { errors: { Destination: ['x'] } }, BAD_REQUEST);

      expect(textOf(field('private-destinations-destination-error'))).toBe('This is not an address, a network or a server name.');
      expect(field('private-destinations-destination').getAttribute('aria-describedby')).toBe('private-destinations-destination-hint private-destinations-destination-error');
      expect(found()).toEqual([]);
      expect(field('private-destinations-no-candidates')).toBeNull();
    });

    it('drops the result when the text changes, so the list always belongs to the text', async () => {
      await create();
      await check('192.168.1.20');
      expect(found().length).toBe(4);

      await type('private-destinations-destination', '192.168.1.21');

      expect(found()).toEqual([]);
    });
  });

  describe('approving an address', () => {
    it('sends the address with the port and the trimmed note, then shows a toast, reloads the list and empties the fields', async () => {
      await create({ ...LIST, entries: [] });

      await type('private-destinations-port', '993');
      await type('private-destinations-note', '  Office mail server ');
      await check('mail.office.example');
      await click(approveOf(found()[0]) as HTMLElement);

      const post = write('POST');
      expect(post.request.url).toBe(URL);
      expect(post.request.body).toEqual({ network: '192.168.1.20', port: 993, note: 'Office mail server' });
      expect(approveOf(found()[0])?.disabled).toBe(true);

      await answer(post, LIST.entries[0], CREATED);
      await reload({ ...LIST, entries: [LIST.entries[0]] });

      expect(toastTexts()).toEqual(['Destination approved.']);
      expect(rows().map((row) => textOf(row.querySelector('.entry-destination')))).toEqual(['192.168.1.20:993']);
      expect(found()).toEqual([]);
      expect(field<HTMLInputElement>('private-destinations-destination').value).toBe('');
      expect(field<HTMLInputElement>('private-destinations-port').value).toBe('');
      expect(field<HTMLInputElement>('private-destinations-note').value).toBe('');
    });

    it('sends no port and no note as null', async () => {
      await create();
      await check('10.0.0.0/8', [{ network: '10.0.0.0/8', state: 'Approvable' }]);
      await click(approveOf(found()[0]) as HTMLElement);

      const post = write('POST');
      expect(post.request.body).toEqual({ network: '10.0.0.0/8', port: null, note: null });
      await answer(post, LIST.entries[2], CREATED);
      await reload();
    });

    it('approves an address of the server itself with the port', async () => {
      await create();
      await check('localhost', [{ network: '::1', state: 'ApprovableWithPort' }]);
      await type('private-destinations-port', '11434');
      await click(approveOf(found()[0]) as HTMLElement);

      const post = write('POST');
      expect(post.request.body).toEqual({ network: '::1', port: 11434, note: null });
      await answer(post, LIST.entries[1], CREATED);
      await reload();
    });

    it.each(BAD_PORTS)('refuses the port text "%s" without a request, never as every port', async (port) => {
      await create();
      await check('192.168.1.20');
      await type('private-destinations-port', port);
      await click(approveOf(found()[0]) as HTMLElement);

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('private-destinations-port-error'))).toBe('The port must be a number from 1 to 65535.');
    });

    it('takes a port with blanks around it', async () => {
      await create();
      await check('192.168.1.20');
      await type('private-destinations-port', ' 993 ');
      await click(approveOf(found()[0]) as HTMLElement);

      const post = write('POST');
      expect(post.request.body).toEqual({ network: '192.168.1.20', port: 993, note: null });
      await answer(post, LIST.entries[0], CREATED);
      await reload();
    });

    it('refuses a port outside 1 to 65535 without a request', async () => {
      await create();
      await check('192.168.1.20');
      await type('private-destinations-port', '70000');
      await click(approveOf(found()[0]) as HTMLElement);

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('private-destinations-port-error'))).toBe('The port must be a number from 1 to 65535.');
      expect(field('private-destinations-port').getAttribute('aria-invalid')).toBe('true');
      expect(found().length).toBe(4);
    });

    it('shows what the API refuses at the port, at the note and for the card, and keeps the result and the fields', async () => {
      await create();
      await check('192.168.1.20');
      await click(approveOf(found()[0]) as HTMLElement);
      await answer(write('POST'), { errors: { PortRequired: ['x'], Note: ['y'], NetworkTaken: ['z'] } }, BAD_REQUEST);

      expect(textOf(field('private-destinations-port-error'))).toBe('An address of the server itself can only be approved together with a port.');
      expect(textOf(field('private-destinations-note-error'))).toContain('At most 100 characters');
      expect(textOf(field('private-destinations-error'))).toBe('This address is already in the list with this port.');
      expect(field('private-destinations-candidates').compareDocumentPosition(field('private-destinations-error')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
      expect(field('private-destinations-error').compareDocumentPosition(field('private-destinations-list')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
      expect(found().length).toBe(4);
      expect(field<HTMLInputElement>('private-destinations-destination').value).toBe('192.168.1.20');
      expect(toastTexts()).toEqual([]);
    });

    it.each([
      ['Network', 'This is not a valid address or network.'],
      ['NetworkNotPrivate', 'This address is on the internet. It needs no approval.'],
      ['NetworkNeverApprovable', 'This address cannot be approved.'],
      ['Port', 'The port must be a number from 1 to 65535.'],
    ])('says in plain words what the key %s of a 400 means', async (key, text) => {
      await create();
      await check('192.168.1.20');
      await click(approveOf(found()[0]) as HTMLElement);
      await answer(write('POST'), { errors: { [key]: ['x'] } }, BAD_REQUEST);

      expect(textOf(field(key === 'Port' ? 'private-destinations-port-error' : 'private-destinations-error'))).toBe(text);
    });

    it('names a full list with its limit for a 409', async () => {
      await create();
      await check('192.168.1.20');
      await click(approveOf(found()[0]) as HTMLElement);
      await answer(write('POST'), { result: 'LimitReached' }, CONFLICT);

      expect(textOf(field('private-destinations-error'))).toBe('The list is full (at most 20 entries). Remove an entry first.');
    });

    it('says that nothing needs approval on the own computer for a 409 and reloads the list', async () => {
      await create();
      await check('192.168.1.20');
      await click(approveOf(found()[0]) as HTMLElement);
      await answer(write('POST'), { result: 'NotAvailableInLocalMode' }, CONFLICT);

      expect(textOf(field('private-destinations-error'))).toBe('On your own computer nothing needs approval.');

      await reload({ ...LIST, internetMode: false });

      expect(field('private-destinations-local-mode')).not.toBeNull();
      expect(field('private-destinations-form')).toBeNull();
    });

    it('names the lock of the IT for a 403 with the title providerSettingsLocked and reloads the list read only', async () => {
      await create();
      await check('192.168.1.20');
      await click(approveOf(found()[0]) as HTMLElement);
      await answer(write('POST'), LOCK, FORBIDDEN);
      await reload({ ...LIST, locked: true });

      expect(textOf(field('private-destinations-error'))).toBe("Your company's IT has set the approved private destinations. You cannot change them.");
      expect(field('private-destinations-locked')).not.toBeNull();
      expect(field('private-destinations-form')).toBeNull();
      expect(toastTexts()).toEqual([]);
    });
  });

  describe('changing an entry', () => {
    it('opens the editor in the row with the stored values and sends a PUT with the port and the note to its id', async () => {
      await create();

      const focus = vi.spyOn(HTMLInputElement.prototype, 'focus');
      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      expect(rows()[0].querySelector('#private-destinations-editor')).not.toBeNull();
      expect(focus.mock.contexts).toContain(field('private-destinations-edit-port'));
      focus.mockRestore();
      expect(textOf(rows()[0].querySelector('.entry-network'))).toBe('192.168.1.20');
      expect(field<HTMLInputElement>('private-destinations-edit-port').value).toBe('993');
      expect(field<HTMLInputElement>('private-destinations-edit-note').value).toBe('Office mail server');

      await type('private-destinations-edit-port', '143');
      await type('private-destinations-edit-note', '   ');
      await click(field('private-destinations-save'));

      const put = write('PUT');
      expect(put.request.url).toBe(`${URL}/${ID}`);
      expect(put.request.body).toEqual({ port: 143, note: null });
      expect(field<HTMLButtonElement>('private-destinations-save').disabled).toBe(true);

      await answer(put, { ...LIST.entries[0], port: 143, note: null }, OK);
      await reload();

      expect(field('private-destinations-editor')).toBeNull();
      expect(toastTexts()).toEqual(['Saved.']);
    });

    it('removes the port of an entry with an empty field', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      await type('private-destinations-edit-port', '');
      await click(field('private-destinations-save'));

      const put = write('PUT');
      expect(put.request.body).toEqual({ port: null, note: 'Office mail server' });
      await answer(put, { ...LIST.entries[0], port: null }, OK);
      await reload();
    });

    it('saves with Enter and cancels with Escape', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-edit') as HTMLElement);
      field('private-destinations-edit-note').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle(fixture);
      const put = write('PUT');
      expect(put.request.url).toBe(`${URL}/${OTHER_ID}`);
      expect(put.request.body).toEqual({ port: 11434, note: null });
      await answer(put, LIST.entries[1], OK);
      await reload();

      await click(rows()[1].querySelector('.entry-edit') as HTMLElement);
      field('private-destinations-edit-port').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await settle(fixture);

      expect(field('private-destinations-editor')).toBeNull();
      http.expectNone((request) => request.method === 'PUT');
    });

    it('refuses a port outside 1 to 65535 without a request, at the field of the editor', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      await type('private-destinations-edit-port', '0');
      await click(field('private-destinations-save'));

      http.expectNone((request) => request.method === 'PUT');
      expect(textOf(field('private-destinations-edit-port-error'))).toBe('The port must be a number from 1 to 65535.');
      expect(textOf(field('private-destinations-port-error'))).toBe('');
      expect(field('private-destinations-editor')).not.toBeNull();
    });

    it.each(BAD_PORTS)('refuses the port text "%s" in the editor without a request, never as every port', async (port) => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      await type('private-destinations-edit-port', port);
      await click(field('private-destinations-save'));

      http.expectNone((request) => request.method === 'PUT');
      expect(textOf(field('private-destinations-edit-port-error'))).toBe('The port must be a number from 1 to 65535.');
      expect(field('private-destinations-edit-port').getAttribute('aria-invalid')).toBe('true');
    });

    it('takes a port with blanks around it in the editor', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      await type('private-destinations-edit-port', ' 993 ');
      await click(field('private-destinations-save'));

      const put = write('PUT');
      expect(put.request.body).toEqual({ port: 993, note: 'Office mail server' });
      await answer(put, LIST.entries[0], OK);
      await reload();
    });

    it('drops the editor when a save meets the lock of the IT and the list comes back read only', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      await click(field('private-destinations-save'));
      await answer(write('PUT'), LOCK, FORBIDDEN);
      await reload({ ...LIST, locked: true });

      expect(field('private-destinations-editor')).toBeNull();
      expect(field('private-destinations-edit-port')).toBeNull();
      expect(textOf(field('private-destinations-error'))).toBe("Your company's IT has set the approved private destinations. You cannot change them.");
    });

    it('shows what the API refuses at the fields of the editor and keeps it open', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-edit') as HTMLElement);
      await type('private-destinations-edit-port', '');
      await click(field('private-destinations-save'));
      await answer(write('PUT'), { errors: { PortRequired: ['x'], Note: ['y'] } }, BAD_REQUEST);

      expect(textOf(field('private-destinations-edit-port-error'))).toBe('An address of the server itself can only be approved together with a port.');
      expect(textOf(field('private-destinations-edit-note-error'))).toContain('At most 100 characters');
      expect(textOf(field('private-destinations-port-error'))).toBe('');
      expect(textOf(field('private-destinations-note-error'))).toBe('');
      expect(field('private-destinations-editor')).not.toBeNull();
      expect(toastTexts()).toEqual([]);
    });

    it('closes the editor, names the vanished entry and reloads the list for a 404', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-edit') as HTMLElement);
      await click(field('private-destinations-save'));
      await answer(write('PUT'), null, { status: 404, statusText: 'Not Found' });
      await reload({ ...LIST, entries: [LIST.entries[0], LIST.entries[2]] });

      expect(field('private-destinations-editor')).toBeNull();
      expect(textOf(field('private-destinations-error'))).toBe('This entry no longer exists. The list was loaded again.');
      expect(rows().length).toBe(2);
    });
  });

  describe('removing an entry', () => {
    it('sends a DELETE to its id at once, reloads the list and shows a toast', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-remove') as HTMLElement);

      const remove = write('DELETE');
      expect(remove.request.url).toBe(`${URL}/${OTHER_ID}`);
      await answer(remove, null, NO_CONTENT);
      await reload({ ...LIST, entries: [LIST.entries[0], LIST.entries[2]] });

      expect(rows().length).toBe(2);
      expect(toastTexts()).toEqual(['Approval removed.']);
    });

    it('names a failed removal for the whole card', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-remove') as HTMLElement);
      write('DELETE').error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(field('private-destinations-error'))).toContain('Distill does not answer');
      expect(toastTexts()).toEqual([]);
    });
  });
});
