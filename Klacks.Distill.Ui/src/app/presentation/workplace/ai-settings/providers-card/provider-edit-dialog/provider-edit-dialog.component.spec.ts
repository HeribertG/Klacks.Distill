// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { LlmProvider } from '../../../../../domain/models/llm/llm-provider.interface';
import { providerOf } from '../../../../../testing/ai-settings.testing';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../../testing/username-hint.testing';
import { ToastService } from '../../../../toast/toast.service';
import { ProviderEditDialogComponent } from './provider-edit-dialog.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('ProviderEditDialogComponent', () => {
  let fixture: ComponentFixture<ProviderEditDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (provider: LlmProvider = providerOf()): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [ProviderEditDialogComponent],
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
    fixture = TestBed.createComponent(ProviderEditDialogComponent);
    fixture.componentInstance.configure(provider);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const keyField = (): HTMLInputElement => field<HTMLInputElement>('provider-edit-key');
  const addressField = (): HTMLInputElement => field<HTMLInputElement>('provider-edit-address');
  const nameField = (): HTMLInputElement => field<HTMLInputElement>('provider-edit-name');
  const versionField = (): HTMLInputElement => field<HTMLInputElement>('provider-edit-api-version');
  const priorityField = (): HTMLInputElement => field<HTMLInputElement>('provider-edit-priority');
  const requiresKeyField = (): HTMLInputElement => field<HTMLInputElement>('provider-edit-requires-key');
  const submit = async (): Promise<void> => {
    field<HTMLButtonElement>('provider-edit-submit').click();
    await settle(fixture);
  };
  const updateRequest = (): TestRequest => http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' });
  const flushReloads = (): void => {
    http.match('/api/llm/providers').forEach((request) => request.flush([]));
    http.match('/api/llm/models').forEach((request) => request.flush([]));
  };
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));

  afterEach(() => http.verify());

  describe('opening', () => {
    it('names the provider in the title', async () => {
      await open();

      expect(textOf(host.querySelector('.modal-title'))).toBe('Edit provider "DeepSeek"');
    });

    it('opens with an empty key field although a key is stored, and explains that an empty field keeps it', async () => {
      await open(providerOf({ hasApiKey: true }));

      expect(keyField().value).toBe('');
      expect(textOf(host)).toContain('Leave empty = keep the stored key');
      expect(textOf(host)).toContain('never shows a stored key again');
      expect(textOf(host)).toContain('on the server');
    });

    it('makes the key field a password field with new-password, the opt-out attributes and a hidden identity of its own, never the owner', async () => {
      await open();

      expect(keyField().type).toBe('password');
      expect(keyField().getAttribute('autocomplete')).toBe('new-password');
      expect(keyField().getAttribute('name')).toBe('api-key');
      expect(keyField().getAttribute('maxlength')).toBe('800');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'api-key:deepseek');
    });

    it('names the provider in the hidden identity, so two providers are two identities', async () => {
      await open(providerOf({ providerId: 'openai', providerName: 'OpenAI' }));

      expectUsernameHint(host, 'api-key:openai');
    });

    it('has no hidden identity and no secret field while "delete the stored key" is checked', async () => {
      await open(providerOf({ hasApiKey: true }));

      field<HTMLInputElement>('provider-edit-clear').click();
      await settle(fixture);

      expect(host.querySelector('input[autocomplete="username"]')).toBeNull();
      expect(host.querySelector('input[type="password"]')).toBeNull();
    });

    it('prefills the address and the enabled switch from the provider', async () => {
      await open(providerOf({ baseUrl: 'https://api.deepseek.com/v1/', isEnabled: false }));

      expect(addressField().value).toBe('https://api.deepseek.com/v1/');
      expect(addressField().getAttribute('maxlength')).toBe('500');
      expect(field<HTMLInputElement>('provider-edit-enabled').checked).toBe(false);
    });

    it('prefills name, API version, priority and "needs a key" from the provider', async () => {
      await open(providerOf({ providerName: 'DeepSeek', apiVersion: '2024-06-01', priority: 7, requiresApiKey: false }));

      expect(nameField().value).toBe('DeepSeek');
      expect(nameField().getAttribute('maxlength')).toBe('100');
      expect(versionField().value).toBe('2024-06-01');
      expect(versionField().getAttribute('maxlength')).toBe('50');
      expect(priorityField().value).toBe('7');
      expect(priorityField().getAttribute('min')).toBe('1');
      expect(priorityField().getAttribute('max')).toBe('100');
      expect(requiresKeyField().checked).toBe(false);
    });

    it('shows an empty API version field for a provider without one', async () => {
      await open(providerOf({ apiVersion: null }));

      expect(versionField().value).toBe('');
    });

    it('has no field for the id, which cannot be changed', async () => {
      await open();

      expect(host.querySelector('#provider-edit-id')).toBeNull();
    });

    it('says that a stored key lives on the server and is never shown again', async () => {
      await open();

      expect(textOf(host.querySelector('#provider-edit-key-hint'))).toBe(
        'Distill stores a key encrypted on the server and never shows a stored key again. Leave empty = keep the stored key.',
      );
    });

    it('offers "delete the stored key" only when a key is stored', async () => {
      await open(providerOf({ hasApiKey: false }));
      expect(field('provider-edit-clear')).toBeNull();
    });

    it('hides the key field while "delete the stored key" is checked', async () => {
      await open(providerOf({ hasApiKey: true }));

      field<HTMLInputElement>('provider-edit-clear').click();
      await settle(fixture);

      expect(keyField()).toBeNull();
    });
  });

  describe('warning about the address', () => {
    it('is not shown before the address is changed', async () => {
      await open();
      expect(host.querySelector('.address-warning')).toBeNull();
    });

    it('is shown, and says that the stored key is deleted, when the server is changed', async () => {
      await open();

      typeInto(addressField(), 'https://proxy.example.org/v1/');
      await settle(fixture);

      expect(textOf(host.querySelector('.address-warning'))).toContain('Distill then deletes the stored key');
    });

    it('is not shown when only the path changes', async () => {
      await open();

      typeInto(addressField(), 'https://api.deepseek.com/v2/');
      await settle(fixture);

      expect(host.querySelector('.address-warning')).toBeNull();
    });

    it('is not shown when a new key is typed together with the new address', async () => {
      await open();

      typeInto(addressField(), 'https://proxy.example.org/v1/');
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      expect(host.querySelector('.address-warning')).toBeNull();
    });

    it('is not shown when no key is stored (nothing to lose)', async () => {
      await open(providerOf({ hasApiKey: false }));

      typeInto(addressField(), 'https://proxy.example.org/v1/');
      await settle(fixture);

      expect(host.querySelector('.address-warning')).toBeNull();
    });
  });

  describe('saving', () => {
    it('sends no apiKey when the key field was left empty, shows a toast and closes', async () => {
      await open();

      await submit();
      const request = updateRequest();
      expect(Object.keys(request.request.body as object)).not.toContain('apiKey');
      expect(request.request.body).toEqual({ clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
    });

    it('shows the switch on while a key is typed for a switched-off provider, sends it switched on and closes with the provider id', async () => {
      await open(providerOf({ isEnabled: false, hasApiKey: false }));
      expect(field<HTMLInputElement>('provider-edit-enabled').checked).toBe(false);

      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(field<HTMLInputElement>('provider-edit-enabled').checked).toBe(true);
      expect(field<HTMLInputElement>('provider-edit-enabled').disabled).toBe(true);
      expect(textOf(host.querySelector('#provider-edit-enabled-hint'))).toContain('Saving a new key switches the provider on');

      await submit();
      const request = updateRequest();
      expect((request.request.body as { isEnabled: boolean }).isEnabled).toBe(true);
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ keySavedFor: 'deepseek' });
    });

    it('closes without a provider id when no key was saved', async () => {
      await open();

      await submit();
      updateRequest().flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ keySavedFor: null });
    });

    it('sends the typed key, and the field and the model are empty after the save', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);

      await submit();
      expect(fixture.componentInstance.apiKey()).toBe('');
      const request = updateRequest();
      expect(request.request.body).toEqual({ apiKey: SECRET_KEY, clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true });
      expect(JSON.stringify(request.request.body)).not.toContain('api-key:');
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(keyField().value).toBe('');
      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it('empties the key field and the model when the save fails, names the failure and keeps the dialog open', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      updateRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(keyField().value).toBe('');
      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(alertText()).toContain('does not accept these details');
      expect(alertText()).toContain('Enter the key again');
      expect(textOf(host)).not.toContain(SECRET_KEY);
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('does not tell to enter the key again when no key was typed', async () => {
      await open();

      await submit();
      updateRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).not.toContain('Enter the key again');
    });

    it('sends clearApiKey and no key when "delete the stored key" is checked', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      field<HTMLInputElement>('provider-edit-clear').click();
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe('');

      await submit();
      const request = updateRequest();
      expect(request.request.body).toEqual({ clearApiKey: true, requiresApiKey: true, priority: 10, isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends the changed address and the typed key in one request', async () => {
      await open();
      typeInto(addressField(), ' https://proxy.example.org/v1/ ');
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      const request = updateRequest();
      expect(request.request.body).toEqual({
        apiKey: SECRET_KEY,
        clearApiKey: false,
        requiresApiKey: true,
        baseUrl: 'https://proxy.example.org/v1/',
        priority: 10,
        isEnabled: true,
      });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends the changed name, API version, priority and "needs a key"', async () => {
      await open();
      typeInto(nameField(), ' DeepSeek EU ');
      typeInto(versionField(), ' 2025-01-01 ');
      typeInto(priorityField(), '55');
      requiresKeyField().click();
      await settle(fixture);

      await submit();
      const request = updateRequest();
      expect(request.request.body).toEqual({
        providerName: 'DeepSeek EU',
        clearApiKey: false,
        requiresApiKey: false,
        apiVersion: '2025-01-01',
        priority: 55,
        isEnabled: true,
      });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('hides the key field, wipes the typed key and sends no key while "needs a key" is off, and the field comes back empty', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      requiresKeyField().click();
      await settle(fixture);
      expect(keyField()).toBeNull();
      expect(fixture.componentInstance.apiKey()).toBe('');

      requiresKeyField().click();
      await settle(fixture);
      expect(keyField()).not.toBeNull();
      expect(keyField().value).toBe('');
      expect(fixture.componentInstance.apiKey()).toBe('');

      requiresKeyField().click();
      await settle(fixture);
      await submit();
      const request = updateRequest();
      expect(request.request.body).toEqual({ clearApiKey: false, requiresApiKey: false, priority: 10, isEnabled: true });
      expect(JSON.stringify(request.request.body)).not.toContain(SECRET_KEY);
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('hides "delete the stored key" while "needs a key" is off and sends clearApiKey false', async () => {
      await open(providerOf({ hasApiKey: true }));
      field<HTMLInputElement>('provider-edit-clear').click();
      await settle(fixture);

      requiresKeyField().click();
      await settle(fixture);
      expect(field('provider-edit-clear')).toBeNull();

      await submit();
      const request = updateRequest();
      expect(request.request.body).toEqual({ clearApiKey: false, requiresApiKey: false, priority: 10, isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends an emptied stored API version as the empty text, which clears it', async () => {
      await open(providerOf({ apiVersion: '2024-06-01' }));
      typeInto(versionField(), '');
      await settle(fixture);

      await submit();
      const request = updateRequest();
      expect(request.request.body).toEqual({ apiVersion: '', clearApiKey: false, requiresApiKey: true, priority: 10, isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('leaves the API version out when it is not changed, and sends the changed value as it is', async () => {
      await open(providerOf({ apiVersion: '2024-06-01' }));

      await submit();
      const unchanged = updateRequest();
      expect(Object.keys(unchanged.request.body as object)).not.toContain('apiVersion');
      unchanged.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends the enabled switch', async () => {
      await open();
      field<HTMLInputElement>('provider-edit-enabled').click();
      await settle(fixture);

      await submit();
      const request = updateRequest();
      expect((request.request.body as { isEnabled: boolean }).isEnabled).toBe(false);
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();

      await submit();
      await submit();

      const requests = http.match({ method: 'PUT', url: '/api/llm/providers/deepseek' });
      expect(requests.length).toBe(1);
      expect(field<HTMLButtonElement>('provider-edit-submit').disabled).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushReloads();
    });

    it.each([
      ['BaseUrl', 'The address must start with https://'],
      ['ProviderName', 'Enter the name of the provider.'],
      ['ApiVersion', 'The API version may contain only letters'],
      ['Priority', 'The priority must be a whole number from 1 to 100.'],
      ['ApiKey', 'An entry is longer than allowed.'],
    ])('names the field %s that the API refuses (400), by its key only', async (field400, expected) => {
      await open();

      await submit();
      updateRequest().flush({ title: 'x', status: 400, errors: { [field400]: ['Server text that must not be shown'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain(expected);
      expect(alertText()).not.toContain('Server text');
      flushReloads();
    });

    it('keeps the general text for a 400 that names no known field', async () => {
      await open();

      await submit();
      updateRequest().flush({ title: 'x', status: 400 }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('Distill does not accept these details: check the name');
      flushReloads();
    });

    it('says that the provider is gone on a 404 and reloads the lists', async () => {
      await open();

      await submit();
      updateRequest().flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(alertText()).toContain('no longer exists');
      flushReloads();
    });

    it('says that Distill does not answer when the API is unreachable', async () => {
      await open();

      await submit();
      updateRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
    });
  });

  describe('the key of a provider that needs none', () => {
    it('says that the stored key is deleted on saving while "needs a key" is off and a key is stored', async () => {
      await open(providerOf({ hasApiKey: true }));
      const hint = (): string => textOf(field('provider-edit-requires-key-hint'));
      expect(hint()).toBe('');

      requiresKeyField().click();
      await settle(fixture);
      expect(hint()).toBe('The stored key is deleted when you save.');
      expect(field('provider-edit-requires-key-hint').getAttribute('role')).toBe('status');
      expect(requiresKeyField().getAttribute('aria-describedby')).toBe('provider-edit-requires-key-hint');

      requiresKeyField().click();
      await settle(fixture);
      expect(hint()).toBe('');
    });

    it('says nothing about a key when none is stored', async () => {
      await open(providerOf({ hasApiKey: false }));

      requiresKeyField().click();
      await settle(fixture);

      expect(textOf(field('provider-edit-requires-key-hint'))).toBe('');
    });
  });

  describe('hints', () => {
    it('says under the name that it must not be empty', async () => {
      await open();

      expect(textOf(field('provider-edit-name-hint'))).toBe('The name must not be empty.');
      expect(nameField().getAttribute('aria-describedby')).toContain('provider-edit-name-hint');
    });

    it('says that the smaller priority comes first, in the list and when the models are updated, and promises no fallback', async () => {
      await open();

      const hint = textOf(field('provider-edit-priority-hint'));
      expect(hint).toBe(
        'Whole number from 1 to 100. The smaller number comes first: in the list of providers and when the models are updated.',
      );
      expect(hint.toLowerCase()).not.toContain('fall');
    });

    it('describes the address rule: https, http to this computer, or http to another computer for a provider that needs no key', async () => {
      await open();

      expect(textOf(field('provider-edit-address-hint'))).toContain('http:// works only for a provider on this computer or for a provider that needs no key');
    });
  });

  describe('checks before sending', () => {
    it('asks for a name when it was emptied, and sends nothing', async () => {
      await open();
      typeInto(nameField(), '   ');
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toBe('Enter the name of the provider.');
    });

    it.each(['0', '101', '', '1.5'])('refuses the priority "%s" and names the range', async (priority) => {
      await open();
      typeInto(priorityField(), priority);
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toBe('The priority must be a whole number from 1 to 100.');
    });

    it('keeps the typed key while the entries are refused (nothing was sent)', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      typeInto(priorityField(), '0');
      await settle(fixture);

      await submit();

      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);
      expect(alertText()).not.toContain('Enter the key again');
    });

    it('refuses an address that is no web address and sends nothing', async () => {
      await open();
      typeInto(addressField(), 'api.example.org');
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toContain('complete web address');
    });

    it.each([
      ['http to another computer while the provider needs a key', 'http://192.168.0.5:11434/v1/'],
      ['an address with a query', 'https://api.example.org/v1/?key=1'],
      ['an address with a fragment', 'https://api.example.org/v1/#top'],
      ['an address with a user name', 'https://user:secret@api.example.org/v1/'],
    ])('refuses %s and sends nothing', async (_name, address) => {
      await open();
      typeInto(addressField(), address);
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toContain('The address must start with https://');
    });

    it('sends http to another computer once the provider needs no key', async () => {
      await open(providerOf({ requiresApiKey: false, hasApiKey: false }));
      typeInto(addressField(), 'http://192.168.0.5:11434/v1/');
      await settle(fixture);

      await submit();
      const request = updateRequest();
      expect(request.request.body).toMatchObject({ baseUrl: 'http://192.168.0.5:11434/v1/', requiresApiKey: false });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('refuses http to another computer when "needs a key" is switched on again, also for the stored address', async () => {
      await open(providerOf({ requiresApiKey: false, hasApiKey: false, baseUrl: 'http://192.168.0.5:11434/v1/' }));
      requiresKeyField().click();
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toContain('The address must start with https://');
    });

    it('accepts http to this computer together with a key', async () => {
      await open(providerOf({ baseUrl: 'http://localhost:11434/v1/' }));

      await submit();
      const request = updateRequest();
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('refuses an address of 500 characters without a trailing slash, because the server adds one', async () => {
      await open();
      typeInto(addressField(), `https://a.example.org/${'p'.repeat(500 - 'https://a.example.org/'.length)}`);
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toBe('An entry is longer than allowed.');
    });

    it('refuses an API version with characters the API does not take', async () => {
      await open();
      typeInto(versionField(), 'v 1');
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toContain('The API version may contain only letters');
    });

    it('asks for an address when the provider has none stored and none is typed', async () => {
      await open(providerOf({ baseUrl: null }));
      expect(textOf(host)).toContain('No address is entered for this provider yet');

      await submit();

      http.expectNone('/api/llm/providers/deepseek');
      expect(alertText()).toContain('Enter the address of the provider');
    });
  });

  describe('cancelling', () => {
    it('empties the key and dismisses the dialog', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      field<HTMLButtonElement>('provider-edit-cancel').click();
      await settle(fixture);

      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(keyField().value).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone('/api/llm/providers/deepseek');
    });

    it('cannot be cancelled while the save runs, so a cancel never pretends to stop it', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      await submit();

      expect(field<HTMLButtonElement>('provider-edit-cancel').disabled).toBe(true);
      expect(field<HTMLButtonElement>('provider-edit-submit').disabled).toBe(true);
      field<HTMLButtonElement>('provider-edit-cancel').click();
      await settle(fixture);
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      const request = updateRequest();
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);
      expect(field<HTMLButtonElement>('provider-edit-cancel')?.disabled ?? false).toBe(false);
    });

    it('empties the key when the dialog is destroyed, which is what Esc and a click on the backdrop do', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);

      fixture.destroy();

      expect(fixture.componentInstance.apiKey()).toBe('');
    });
  });

  describe('the end of the save', () => {
    it('is no longer busy when it closes after a saved key, so that the page can close it', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      updateRequest().flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes without a text of its own when the session ended during the save (401)', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      updateRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
      expect(fixture.componentInstance.apiKey()).toBe('');
    });

    it('shows no "Saved" toast and does not close when the dialog was destroyed before the answer came', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      await submit();
      const request = updateRequest();

      fixture.destroy();

      expect(request.cancelled).toBe(true);
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });
  });
});
