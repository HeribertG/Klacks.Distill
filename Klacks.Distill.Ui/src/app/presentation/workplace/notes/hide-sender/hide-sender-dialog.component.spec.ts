// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { HideSenderDialogComponent } from './hide-sender-dialog.component';
import { HideSenderTarget } from './hide-sender-target.interface';

const URL = '/api/sender-block-rules';
const TARGET: HideSenderTarget = { messageRefId: 'ref-1', senderAddress: 'jobs-noreply@LinkedIn.com', offersDone: true, knownService: false, senderVerified: true };
const CREATED = { status: 201, statusText: 'Created' };
const RULE = {
  id: 'r-1',
  channel: 'Mail',
  scope: 'Address',
  sender: 'jobs-noreply@linkedin.com',
  subjectPhrase: null,
  hitCount: 0,
  lastHitUtc: null,
  createdUtc: '2026-12-10T08:00:00Z',
};

describe('HideSenderDialogComponent', () => {
  let fixture: ComponentFixture<HideSenderDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (target: HideSenderTarget = TARGET): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [HideSenderDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(HideSenderDialogComponent);
    fixture.componentInstance.configure(target);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLElement>(selector).click();
    await settle(fixture);
  };
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const confirm = (): Promise<void> => click('#hide-sender-confirm');
  const post = (): TestRequest => http.expectOne({ method: 'POST', url: URL });
  const answer = async (request: TestRequest, body: object | null, init: { status: number; statusText: string }): Promise<void> => {
    request.flush(body, init);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the form', () => {
    it('shows the title, what hiding does, the sender read only and an empty optional word field', async () => {
      await open();

      expect(textOf(el('#hide-sender-title'))).toBe('Stop showing such mails in Distill');
      expect(textOf(el('#hide-sender-intro'))).toContain('stay in your mailbox');
      expect(textOf(el('#hide-sender-intro'))).toContain('never go to the AI');
      expect(textOf(el('#hide-sender-sender'))).toBe('jobs-noreply@LinkedIn.com');
      expect(host.querySelector('input[value="jobs-noreply@LinkedIn.com"]')).toBeNull();
      expect(textOf(el('label[for="hide-sender-subject"]'))).toBe('Word in the subject (optional)');
      expect(el<HTMLInputElement>('#hide-sender-subject').value).toBe('');
      expect(el<HTMLInputElement>('#hide-sender-subject').maxLength).toBe(100);
    });

    it('shows no forgery hint for a verified sender', async () => {
      await open();

      expect(el('#hide-sender-unverified-hint')).toBeNull();
    });

    it('says below the address that an unverified sender might be forged', async () => {
      await open({ ...TARGET, senderVerified: false });

      expect(textOf(el('#hide-sender-unverified-hint'))).toBe('The sender is not confirmed and could be forged. A rule then also hides mails of the real sender.');
    });

    it('offers the whole domain unchecked, with the domain beside it and no warning yet', async () => {
      await open();

      expect(el<HTMLInputElement>('#hide-sender-whole-domain').checked).toBe(false);
      expect(textOf(el('label[for="hide-sender-whole-domain"]'))).toBe('Hide the whole domain (linkedin.com)');
      expect(el('#hide-sender-domain-warning')).toBeNull();
    });

    it('warns that every address of the domain is hidden while the whole domain is checked', async () => {
      await open();

      await click('#hide-sender-whole-domain');
      expect(textOf(el('#hide-sender-domain-warning'))).toBe('This hides every address of linkedin.com, also real messages and security notices of this service.');

      await click('#hide-sender-whole-domain');
      expect(el('#hide-sender-domain-warning')).toBeNull();
    });

    it('offers no whole domain for a note of a recognised service and posts only the address', async () => {
      await open({ ...TARGET, knownService: true });

      expect(el('#hide-sender-whole-domain')).toBeNull();
      expect(el('#hide-sender-domain-warning')).toBeNull();

      await confirm();
      const request = post();
      expect(request.request.body).toEqual({ messageRefId: 'ref-1', subjectPhrase: null, wholeDomain: false });
      await answer(request, RULE, CREATED);
    });

    it('offers no whole domain for an address without a domain', async () => {
      await open({ ...TARGET, senderAddress: 'no-domain' });

      expect(el('#hide-sender-whole-domain')).toBeNull();
    });

    it('offers "mark this note as done" checked, and not at all when the note cannot be marked done', async () => {
      await open();
      expect(el<HTMLInputElement>('#hide-sender-mark-done').checked).toBe(true);
      expect(textOf(el('label[for="hide-sender-mark-done"]'))).toBe('Mark this note as done');
      http.verify();
      TestBed.resetTestingModule();

      await open({ ...TARGET, offersDone: false });
      expect(el('#hide-sender-mark-done')).toBeNull();
    });
  });

  describe('confirming', () => {
    it('posts the note, no word and only the address, then closes with "mark done"', async () => {
      await open();

      await confirm();
      const request = post();
      expect(request.request.body).toEqual({ messageRefId: 'ref-1', subjectPhrase: null, wholeDomain: false });
      expect(el<HTMLButtonElement>('#hide-sender-confirm').disabled).toBe(true);
      expect(fixture.componentInstance.busy()).toBe(true);
      await answer(request, RULE, CREATED);

      expect(activeModal.close).toHaveBeenCalledWith({ markDone: true });
    });

    it('posts the trimmed word and the whole domain', async () => {
      await open();

      await type('#hide-sender-subject', '  Stellenangebot  ');
      await click('#hide-sender-whole-domain');
      await confirm();
      const request = post();
      expect(request.request.body).toEqual({ messageRefId: 'ref-1', subjectPhrase: 'Stellenangebot', wholeDomain: true });
      await answer(request, RULE, CREATED);
    });

    it('closes without "mark done" when the box was unchecked', async () => {
      await open();

      await click('#hide-sender-mark-done');
      await confirm();
      await answer(post(), RULE, CREATED);

      expect(activeModal.close).toHaveBeenCalledWith({ markDone: false });
    });

    it('closes without "mark done" when the note cannot be marked done', async () => {
      await open({ ...TARGET, offersDone: false });

      await confirm();
      await answer(post(), RULE, CREATED);

      expect(activeModal.close).toHaveBeenCalledWith({ markDone: false });
    });

    it('shows a twin rule at the word field and stays open', async () => {
      await open();

      await type('#hide-sender-subject', 'Job');
      await confirm();
      await answer(post(), { errors: { SubjectPhrase: ['x'] } }, { status: 400, statusText: 'Bad Request' });

      expect(textOf(el('#hide-sender-subject-error'))).toBe('This rule already exists.');
      expect(el('#hide-sender-subject').getAttribute('aria-invalid')).toBe('true');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(el<HTMLButtonElement>('#hide-sender-confirm').disabled).toBe(false);
    });

    it.each([
      [{ errors: { MessageRefId: ['x'] } }, { status: 400, statusText: 'Bad Request' }, 'genuine sender address'],
      [{ errors: { WholeDomain: ['x'] } }, { status: 400, statusText: 'Bad Request' }, 'For a recognised service like LinkedIn, only the single address can be hidden.'],
      [null, { status: 409, statusText: 'Conflict' }, 'The list is full'],
      [null, { status: 404, statusText: 'Not Found' }, 'This note no longer exists.'],
      [null, { status: 403, statusText: 'Forbidden' }, 'recovery code'],
      [null, { status: 500, statusText: 'x' }, 'That did not work'],
    ])('shows the refusal %# for the dialog and stays open', async (body, init, text) => {
      await open();

      await confirm();
      await answer(post(), body, init);

      expect(textOf(el('#hide-sender-error'))).toContain(text);
      expect(textOf(el('#hide-sender-subject-error'))).toBe('');
      expect(activeModal.close).not.toHaveBeenCalled();
    });

    it('stays silent and open when the session ended', async () => {
      await open();

      await confirm();
      await answer(post(), null, { status: 401, statusText: 'Unauthorized' });

      expect(textOf(el('#hide-sender-error'))).toBe('');
      expect(activeModal.close).not.toHaveBeenCalled();
    });
  });

  it('cancels without a request', async () => {
    await open();

    await click('#hide-sender-cancel');

    expect(activeModal.dismiss).toHaveBeenCalled();
    http.expectNone(URL);
  });
});
