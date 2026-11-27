// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ToastService } from '../../../toast/toast.service';
import { AccountAppearanceDialogComponent } from './account-appearance-dialog.component';
import { AccountAppearanceTarget } from './account-appearance-target.interface';

const NAME_PUT = '/api/source-accounts/a-1/display-name';
const ICON_PUT = '/api/source-accounts/a-1/icon';
const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const TARGET: AccountAppearanceTarget = { accountId: 'a-1', shownName: 'Privat', name: 'Privat', kind: 'Imap', iconKey: null };

describe('AccountAppearanceDialogComponent', () => {
  let fixture: ComponentFixture<AccountAppearanceDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (target: AccountAppearanceTarget = TARGET): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [AccountAppearanceDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(MailboxesPageService);
    fixture = TestBed.createComponent(AccountAppearanceDialogComponent);
    fixture.componentInstance.configure(target);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const nameField = (): HTMLInputElement => el<HTMLInputElement>('#account-appearance-name');
  const type = async (value: string): Promise<void> => {
    nameField().value = value;
    nameField().dispatchEvent(new Event('input'));
    await settle(fixture);
  };
  const pick = async (id: string): Promise<void> => {
    el<HTMLInputElement>(`#${id}`).click();
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    el<HTMLButtonElement>('#account-appearance-submit').click();
    await settle(fixture);
  };
  const answerList = (): void => http.expectOne({ method: 'GET', url: LIST }).flush([]);
  const toastTexts = (): string[] =>
    TestBed.inject(ToastService)
      .toasts()
      .map((toast) => toast.textOrTpl);

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('starts with the stored name and icon, offers the default and the twelve icons with their names, and limits the name', async () => {
    await open();

    expect(textOf(el('.modal-title'))).toBe('Edit "Privat"');
    expect(nameField().value).toBe('Privat');
    expect(nameField().getAttribute('maxlength')).toBe('200');
    expect(el<HTMLInputElement>('#account-appearance-icon-default').checked).toBe(true);
    const options = Array.from(host.querySelectorAll('.icon-option')).map((option) => textOf(option));
    expect(options.length).toBe(13);
    expect(options[0]).toBe('Default');
    expect(options).toContain('Forum');
    expect(host.querySelectorAll('.icon-option app-account-icon').length).toBe(13);
  });

  it('sends the new name only when only the name changed, and says it in a toast', async () => {
    await open();
    await type('  Arbeit  ');
    await submit();

    const request = http.expectOne({ method: 'PUT', url: NAME_PUT });
    expect(request.request.body).toEqual({ displayName: 'Arbeit' });
    request.flush(null, NO_CONTENT);
    http.expectNone({ method: 'PUT', url: ICON_PUT });
    answerList();
    await settle(fixture);

    expect(toastTexts()).toEqual(['"Arbeit" is saved.']);
    expect(activeModal.close).toHaveBeenCalledWith(true);
  });

  it('sends the name first and then the icon when both changed', async () => {
    await open();
    await type('Arbeit');
    await pick('account-appearance-icon-network-forum');
    await submit();

    http.expectNone({ method: 'PUT', url: ICON_PUT });
    http.expectOne({ method: 'PUT', url: NAME_PUT }).flush(null, NO_CONTENT);
    const icon = http.expectOne({ method: 'PUT', url: ICON_PUT });
    expect(icon.request.body).toEqual({ iconKey: 'network-forum' });
    icon.flush(null, NO_CONTENT);
    answerList();
  });

  it('goes back to the default with iconKey null', async () => {
    await open({ ...TARGET, iconKey: 'mail-at' });
    expect(el<HTMLInputElement>('#account-appearance-icon-mail-at').checked).toBe(true);

    await pick('account-appearance-icon-default');
    await submit();

    const icon = http.expectOne({ method: 'PUT', url: ICON_PUT });
    expect(icon.request.body).toEqual({ iconKey: null });
    icon.flush(null, NO_CONTENT);
    answerList();
  });

  it('closes without a request when nothing changed', async () => {
    await open();
    await submit();

    http.expectNone({ method: 'PUT', url: NAME_PUT });
    http.expectNone({ method: 'PUT', url: ICON_PUT });
    expect(activeModal.close).toHaveBeenCalledWith(false);
  });

  it('asks for a name instead of sending an empty one', async () => {
    await open();
    await type('   ');
    await submit();

    http.expectNone({ method: 'PUT', url: NAME_PUT });
    expect(textOf(el('#account-appearance-error'))).toBe('Enter a name.');
  });

  it('starts with an empty field and the chat default for a Slack workspace without a usable name', async () => {
    await open({ ...TARGET, shownName: 'Slack workspace', name: '', kind: 'Slack' });

    expect(nameField().value).toBe('');
    expect(el('#account-appearance-icon-default').closest('label')?.querySelector('svg')?.getAttribute('data-icon')).toBe('chat-dots');
  });

  it('says why the server refused the name', async () => {
    await open();
    await type('Arbeit');
    await submit();

    http.expectOne({ method: 'PUT', url: NAME_PUT }).flush(null, { status: 400, statusText: 'Bad Request' });
    answerList();
    await settle(fixture);

    expect(textOf(el('#account-appearance-error'))).toBe('Distill did not accept the name or the icon. The name may not be empty and may have at most 200 characters.');
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('changes only the icon of an account without a usable name, without asking for a name', async () => {
    await open({ ...TARGET, shownName: 'Slack workspace', name: '', kind: 'Slack' });
    await pick('account-appearance-icon-chat-smile');
    await submit();

    http.expectNone({ method: 'PUT', url: NAME_PUT });
    http.expectOne({ method: 'PUT', url: ICON_PUT }).flush(null, NO_CONTENT);
    answerList();
    await settle(fixture);
    expect(activeModal.close).toHaveBeenCalledWith(true);
  });

  it('stays open with the reason when the icon fails after the name was stored', async () => {
    await open();
    await type('Arbeit');
    await pick('account-appearance-icon-mail-at');
    await submit();

    http.expectOne({ method: 'PUT', url: NAME_PUT }).flush(null, NO_CONTENT);
    http.expectOne({ method: 'PUT', url: ICON_PUT }).flush(null, { status: 500, statusText: 'Server Error' });
    answerList();
    await settle(fixture);

    expect(textOf(el('#account-appearance-error'))).toBe('That did not work. Please try again.');
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('closes without a text when the session ended (401)', async () => {
    await open();
    await type('Arbeit');
    await submit();

    http.expectOne({ method: 'PUT', url: NAME_PUT }).flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalled();
    expect(toastTexts()).toEqual([]);
  });

  it('closes by itself when the account is gone', async () => {
    await open();
    await type('Arbeit');
    await submit();

    http.expectOne({ method: 'PUT', url: NAME_PUT }).flush(null, { status: 404, statusText: 'Not Found' });
    answerList();
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalled();
  });
});
