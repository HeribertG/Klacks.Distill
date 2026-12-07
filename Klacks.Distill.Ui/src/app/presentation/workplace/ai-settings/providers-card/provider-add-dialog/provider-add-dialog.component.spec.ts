// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../../testing/username-hint.testing';
import { ToastService } from '../../../../toast/toast.service';
import { ProviderAddDialogComponent } from './provider-add-dialog.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const PROVIDERS_URL = '/api/llm/providers';

describe('ProviderAddDialogComponent', () => {
  let fixture: ComponentFixture<ProviderAddDialogComponent>;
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
      imports: [ProviderAddDialogComponent],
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
    fixture = TestBed.createComponent(ProviderAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const idField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-id');
  const nameField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-name');
  const addressField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-address');
  const versionField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-api-version');
  const priorityField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-priority');
  const requiresKeyField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-requires-key');
  const keyField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-key');
  const enabledField = (): HTMLInputElement => field<HTMLInputElement>('provider-add-enabled');
  const fillRequired = async (): Promise<void> => {
    typeInto(idField(), 'my-ai');
    typeInto(nameField(), 'My AI');
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    field<HTMLButtonElement>('provider-add-submit').click();
    await settle(fixture);
  };
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: PROVIDERS_URL });
  const flushReloads = (): void => {
    http.match(PROVIDERS_URL).forEach((request) => request.flush([]));
    http.match('/api/llm/models').forEach((request) => request.flush([]));
  };
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));

  afterEach(() => http.verify());

  describe('opening', () => {
    it('has a title and empty fields, priority 10, "needs a key" checked and the provider switched off', async () => {
      await open();

      expect(textOf(host.querySelector('.modal-title'))).toBe('Add provider');
      expect(idField().value).toBe('');
      expect(nameField().value).toBe('');
      expect(addressField().value).toBe('');
      expect(versionField().value).toBe('');
      expect(priorityField().value).toBe('10');
      expect(requiresKeyField().checked).toBe(true);
      expect(enabledField().checked).toBe(false);
      expect(textOf(host)).toContain('A new provider without a key is switched off at first');
    });

    it('limits the entries to the lengths of the API', async () => {
      await open();

      expect(idField().getAttribute('maxlength')).toBe('50');
      expect(nameField().getAttribute('maxlength')).toBe('100');
      expect(addressField().getAttribute('maxlength')).toBe('500');
      expect(versionField().getAttribute('maxlength')).toBe('50');
      expect(keyField().getAttribute('maxlength')).toBe('800');
      expect(priorityField().getAttribute('min')).toBe('1');
      expect(priorityField().getAttribute('max')).toBe('100');
    });

    it('makes the key field a password field with new-password, the opt-out attributes and a hidden identity of its own', async () => {
      await open();

      expect(keyField().type).toBe('password');
      expect(keyField().getAttribute('autocomplete')).toBe('new-password');
      expect(keyField().getAttribute('name')).toBe('api-key');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'api-key:');

      typeInto(idField(), ' my-ai ');
      await settle(fixture);
      expectUsernameHint(host, 'api-key:my-ai');
    });

    it('says that the key is stored on the server, encrypted, and never shown again', async () => {
      await open();

      expect(textOf(host.querySelector('#provider-add-key-hint'))).toBe(
        'Distill stores the key encrypted on the server and never shows it again. Leave empty to enter it later.',
      );
    });

    it('has no key field while "needs a key" is off, and the typed key is gone', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      requiresKeyField().click();
      await settle(fixture);

      expect(keyField()).toBeNull();
      expect(host.querySelector('input[type="password"]')).toBeNull();
      expect(host.querySelector('input[autocomplete="username"]')).toBeNull();
      expect(fixture.componentInstance.apiKey()).toBe('');
    });
  });

  describe('hints', () => {
    it('says that the name must not be empty and ties the hint to the name field', async () => {
      await open();

      expect(textOf(host.querySelector('#provider-add-name-hint'))).toBe('The name must not be empty.');
      const describedBy = host.querySelector('#provider-add-name')?.getAttribute('aria-describedby');
      expect(describedBy).toBe('provider-add-name-hint provider-add-error');
    });

    it('says that the smaller priority comes first, in the list and when the models are updated, and promises no fallback', async () => {
      await open();

      const hint = textOf(host.querySelector('#provider-add-priority-hint'));
      expect(hint).toBe(
        'Whole number from 1 to 100. The smaller number comes first: in the list of providers and when the models are updated.',
      );
      expect(hint.toLowerCase()).not.toContain('fall');
    });

    it('describes the address rule: https, http to this computer, or http to another computer for a provider that needs no key', async () => {
      await open();

      expect(textOf(host.querySelector('#provider-add-address-hint'))).toContain(
        'http:// works only for a provider on this computer, for example http://localhost:11434/v1/, or for a provider that needs no key',
      );
    });
  });

  describe('checks before sending', () => {
    it('asks for an id and sends nothing', async () => {
      await open();
      typeInto(nameField(), 'My AI');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('Enter the ID of the provider.');
    });

    it.each(['my ai', 'my/ai', 'my.ai'])('refuses the id "%s" and sends nothing', async (id) => {
      await open();
      await fillRequired();
      typeInto(idField(), id);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('The ID may contain only letters, digits, - and _.');
    });

    it('asks for a name', async () => {
      await open();
      typeInto(idField(), 'my-ai');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('Enter the name of the provider.');
    });

    it.each(['0', '101', '', '2.5', 'abc'])('refuses the priority "%s" and names the range', async (priority) => {
      await open();
      await fillRequired();
      typeInto(priorityField(), priority);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('The priority must be a whole number from 1 to 100.');
    });

    it('refuses an address that is no web address', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'api.example.org');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('complete web address');
    });

    it.each(['http://api.example.org/v1/', 'https://user:secret@api.example.org/v1/', 'https://api.example.org/v1/#x'])(
      'refuses the address %s because the API would refuse it',
      async (address) => {
        await open();
        await fillRequired();
        typeInto(addressField(), address);
        await settle(fixture);

        await submit();

        http.expectNone(PROVIDERS_URL);
        expect(alertText()).toContain('must start with https://');
      },
    );

    it('refuses an address with a query', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'https://api.example.org/v1/?key=1');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('must start with https://');
    });

    it('refuses an address of 500 characters without a trailing slash, because the server adds one', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), `https://a.example.org/${'p'.repeat(500 - 'https://a.example.org/'.length)}`);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('An entry is longer than allowed.');
    });

    it('refuses an API version with characters the API does not take', async () => {
      await open();
      await fillRequired();
      typeInto(versionField(), 'v 1');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('The API version may contain only letters');
    });

    it('keeps the typed key when the entries are refused before sending (nothing was sent)', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);
      expect(alertText()).not.toContain('key field is empty');
    });
  });

  describe('saving', () => {
    it('sends only the required entries when nothing optional was entered, shows a toast and closes', async () => {
      await open();
      await fillRequired();

      await submit();
      const request = createRequest();
      expect(request.request.body).toEqual({
        providerId: 'my-ai',
        providerName: 'My AI',
        requiresApiKey: true,
        isEnabled: false,
        priority: 10,
      });
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
    });

    it('sends all entries, the key trimmed and the enabled switch as set', async () => {
      await open();
      typeInto(idField(), ' My_AI-2 ');
      typeInto(nameField(), ' My AI ');
      typeInto(addressField(), ' https://api.example.org/v1/ ');
      typeInto(versionField(), ' 2024-06-01 ');
      typeInto(priorityField(), '25');
      typeInto(keyField(), ` ${SECRET_KEY} `);
      enabledField().click();
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect(request.request.body).toEqual({
        providerId: 'My_AI-2',
        providerName: 'My AI',
        apiKey: SECRET_KEY,
        requiresApiKey: true,
        baseUrl: 'https://api.example.org/v1/',
        apiVersion: '2024-06-01',
        isEnabled: true,
        priority: 25,
      });
      expect(JSON.stringify(request.request.body)).not.toContain('api-key:');
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends http to this computer', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'http://localhost:11434/v1/');
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect((request.request.body as { baseUrl: string }).baseUrl).toBe('http://localhost:11434/v1/');
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends http to another computer only for a provider that needs no key', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'http://192.168.0.5:11434/v1/');
      await settle(fixture);

      await submit();
      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('must start with https://');

      requiresKeyField().click();
      await settle(fixture);
      await submit();
      const request = createRequest();
      expect(request.request.body).toMatchObject({ baseUrl: 'http://192.168.0.5:11434/v1/', requiresApiKey: false });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends no key for a provider that needs none, even when one was typed before', async () => {
      await open();
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      requiresKeyField().click();
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect(request.request.body).toEqual({
        providerId: 'my-ai',
        providerName: 'My AI',
        requiresApiKey: false,
        isEnabled: false,
        priority: 10,
      });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('empties the key field and the model before the request, and after the save', async () => {
      await open();
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);

      await submit();
      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(keyField().value).toBe('');
      const request = createRequest();
      expect((request.request.body as { apiKey: string }).apiKey).toBe(SECRET_KEY);
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it.each([
      ['ProviderId', 'The ID may contain only letters, digits, - and _.'],
      ['ProviderName', 'Enter the name of the provider.'],
      ['BaseUrl', 'The address must start with https://'],
      ['ApiVersion', 'The API version may contain only letters'],
      ['Priority', 'The priority must be a whole number from 1 to 100.'],
      ['ApiKey', 'An entry is longer than allowed.'],
    ])('names the field %s that the API refuses (400), by its key only', async (field400, expected) => {
      await open();
      await fillRequired();

      await submit();
      createRequest().flush(
        { title: 'x', status: 400, errors: { [field400]: ['Server text that must not be shown'] } },
        { status: 400, statusText: 'Bad Request' },
      );
      await settle(fixture);

      expect(alertText()).toContain(expected);
      expect(alertText()).not.toContain('Server text');
      flushReloads();
    });

    it('keeps the general text for a 400 that names no known field', async () => {
      await open();
      await fillRequired();

      await submit();
      createRequest().flush({ title: 'x', status: 400 }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('Distill does not accept these details. Check the ID');
      flushReloads();
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await fillRequired();

      await submit();
      await submit();

      const requests = http.match({ method: 'POST', url: PROVIDERS_URL });
      expect(requests.length).toBe(1);
      expect(field<HTMLButtonElement>('provider-add-submit').disabled).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushReloads();
    });
  });

  describe('a refusal of the API', () => {
    const refuse = async (status: number, withKey = false): Promise<void> => {
      await open();
      await fillRequired();
      if (withKey) {
        typeInto(keyField(), SECRET_KEY);
        await settle(fixture);
      }
      await submit();
      const request = createRequest();
      if (status === 0) {
        request.error(new ProgressEvent('error'));
      } else {
        request.flush(null, { status, statusText: 'x' });
      }
      await settle(fixture);
    };

    it('says that the id exists on a 409, keeps the dialog open and reloads the lists', async () => {
      await refuse(409);

      expect(alertText()).toBe('A provider with this ID already exists. Choose another ID.');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
      flushReloads();
    });

    it('asks to check the entries on a 400', async () => {
      await refuse(400);

      expect(alertText()).toContain('Check the ID, the address');
      expect(activeModal.close).not.toHaveBeenCalled();
    });

    it('says that Distill does not answer when the API is unreachable (0)', async () => {
      await refuse(0);

      expect(alertText()).toContain('Distill does not answer');
    });

    it('gives the generic text for any other status', async () => {
      await refuse(500);

      expect(alertText()).toBe('That did not work. Please try again.');
    });

    it('keeps the entries, empties the key field, names that and keeps no key anywhere', async () => {
      await refuse(400, true);

      expect(idField().value).toBe('my-ai');
      expect(keyField().value).toBe('');
      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(alertText()).toContain('the key field is empty now');
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it('does not say that the key field was emptied when no key was typed', async () => {
      await refuse(400);

      expect(alertText()).not.toContain('the key field is empty now');
    });

    it('allows sending again after a refusal', async () => {
      await refuse(409);
      flushReloads();
      typeInto(idField(), 'my-ai-2');
      await settle(fixture);

      await submit();

      expect(createRequest().request.body).toMatchObject({ providerId: 'my-ai-2' });
      flushReloads();
    });
  });

  describe('cancelling and leaving', () => {
    it('empties the key and dismisses the dialog on cancel', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      field<HTMLButtonElement>('provider-add-cancel').click();
      await settle(fixture);

      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(keyField().value).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone(PROVIDERS_URL);
    });

    it('cannot be cancelled while the save runs', async () => {
      await open();
      await fillRequired();
      await submit();

      expect(field<HTMLButtonElement>('provider-add-cancel').disabled).toBe(true);
      field<HTMLButtonElement>('provider-add-cancel').click();
      await settle(fixture);
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      createRequest().flush(null, NO_CONTENT);
      flushReloads();
    });

    it('empties the key when the dialog is destroyed, which is what Esc and a click on the backdrop do', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);

      fixture.destroy();

      expect(fixture.componentInstance.apiKey()).toBe('');
    });

    it('is no longer busy when it closes after the save, so that the page can close it', async () => {
      await open();
      await fillRequired();

      await submit();
      createRequest().flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes without a text of its own when the session ended during the save (401), with no key left', async () => {
      await open();
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
      expect(fixture.componentInstance.apiKey()).toBe('');
    });

    it('shows no toast and does not close when the dialog was destroyed before the answer came', async () => {
      await open();
      await fillRequired();
      await submit();
      const request = createRequest();

      fixture.destroy();

      expect(request.cancelled).toBe(true);
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });
  });
});
