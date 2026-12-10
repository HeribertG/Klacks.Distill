// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SenderBlockRule } from '../../../domain/models/sender-block/sender-block-rule.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { SenderBlockCardComponent } from './sender-block-card.component';

const URL = '/api/sender-block-rules';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const OTHER_ID = '0b1f2e3d-4c5a-4c55-9a7e-6f1c2b8e1d2a';
const ADDRESS_RULE: SenderBlockRule = {
  id: ID,
  channel: 'Mail',
  scope: 'Address',
  sender: 'jobs-noreply@linkedin.com',
  subjectPhrase: 'Stellenangebot',
  hitCount: 3,
  lastHitUtc: '2026-12-09T07:00:00Z',
  createdUtc: '2026-12-08T08:00:00Z',
};
const DOMAIN_RULE: SenderBlockRule = {
  id: OTHER_ID,
  channel: 'Mail',
  scope: 'Domain',
  sender: 'news.example.org',
  subjectPhrase: null,
  hitCount: 0,
  lastHitUtc: null,
  createdUtc: '2026-12-01T08:00:00Z',
};
const LIST: readonly SenderBlockRule[] = [ADDRESS_RULE, DOMAIN_RULE];
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SenderBlockCardComponent', () => {
  let fixture: ComponentFixture<SenderBlockCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (rules: readonly SenderBlockRule[] | null = LIST): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SenderBlockCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SenderBlockCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    if (rules === null) {
      http.expectOne(URL).flush(null, { status: 500, statusText: 'x' });
    } else {
      http.expectOne(URL).flush(rules);
    }
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.rule-row'));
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
  const reload = async (rules: readonly SenderBlockRule[] = LIST): Promise<void> => {
    http.expectOne((request) => request.method === 'GET' && request.url === URL).flush(rules);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('has the title, the explanation and the rules: the sender in bold, the whole-domain mark, the word and the hit counter', async () => {
      await create();

      expect(textOf(host.querySelector('h3#sender-block-title'))).toBe('Hidden senders');
      expect(textOf(field('sender-block-intro'))).toContain('never go to the AI');
      expect(textOf(field('sender-block-intro'))).toContain('forged senders always appear');
      const [address, domain] = rows();
      expect(textOf(address.querySelector('strong.rule-sender'))).toBe('jobs-noreply@linkedin.com');
      expect(address.querySelector('.rule-scope')).toBeNull();
      expect(textOf(address.querySelector('.rule-subject'))).toBe('Subject contains "Stellenangebot"');
      expect(textOf(address.querySelector('.rule-hits'))).toMatch(/^3× hidden, last on .*2026/);
      expect(textOf(domain.querySelector('strong.rule-sender'))).toBe('news.example.org');
      expect(textOf(domain.querySelector('.rule-scope'))).toBe('whole domain');
      expect(domain.querySelector('.rule-subject')).toBeNull();
      expect(textOf(domain.querySelector('.rule-hits'))).toBe('Not hidden yet');
    });

    it('offers no plus and no form: rules are made from a note', async () => {
      await create();

      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('button[type="submit"]')).toBeNull();
      expect(host.querySelectorAll('.card-head button').length).toBe(0);
    });

    it('offers the commands of a rule as icons with a tooltip and an accessible name that names the sender', async () => {
      await create();

      const commands = [rows()[0].querySelector<HTMLButtonElement>('.rule-edit'), rows()[0].querySelector<HTMLButtonElement>('.rule-remove')];
      expect(commands.map((button) => button?.getAttribute('aria-label'))).toEqual([
        'Change the word in the subject for jobs-noreply@linkedin.com',
        'Delete the rule for jobs-noreply@linkedin.com',
      ]);
      expect(commands.map((button) => button?.getAttribute('title'))).toEqual(commands.map((button) => button?.getAttribute('aria-label')));
      expect(commands[1]?.classList.contains('tone-danger')).toBe(true);
      for (const button of commands) {
        expect(button?.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('says that there are no hidden senders yet', async () => {
      await create([]);

      expect(textOf(field('sender-block-empty'))).toBe('No hidden senders yet.');
      expect(field('sender-block-list')).toBeNull();
    });

    it('shows a load error with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('sender-block-load-error'))).toBe('That did not work. Please try again.');

      await click(field('sender-block-reload'));
      await reload();

      expect(field('sender-block-load-error')).toBeNull();
      expect(rows().length).toBe(2);
    });
  });

  describe('changing the word in the subject', () => {
    it('opens the editor in the row with the stored word and sends the trimmed word as a PUT to the id', async () => {
      await create();

      const focus = vi.spyOn(HTMLInputElement.prototype, 'focus');
      await click(rows()[0].querySelector('.rule-edit') as HTMLElement);
      expect(rows()[0].querySelector('#sender-block-editor')).not.toBeNull();
      expect(field<HTMLInputElement>('sender-block-subject').value).toBe('Stellenangebot');
      expect(field<HTMLInputElement>('sender-block-subject').maxLength).toBe(100);
      expect(focus.mock.contexts).toContain(field('sender-block-subject'));
      focus.mockRestore();

      await type('sender-block-subject', '  Job  ');
      await click(field('sender-block-save'));

      const put = write('PUT');
      expect(put.request.url).toBe(`${URL}/${ID}`);
      expect(put.request.body).toEqual({ subjectPhrase: 'Job' });
      expect(field<HTMLButtonElement>('sender-block-save').disabled).toBe(true);
      await answer(put, null, NO_CONTENT);
      await reload();

      expect(field('sender-block-editor')).toBeNull();
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('sends null for an empty field, so the word is removed', async () => {
      await create();

      await click(rows()[0].querySelector('.rule-edit') as HTMLElement);
      await type('sender-block-subject', '   ');
      await click(field('sender-block-save'));

      const put = write('PUT');
      expect(put.request.body).toEqual({ subjectPhrase: null });
      await answer(put, null, NO_CONTENT);
      await reload();
    });

    it('saves with Enter and cancels with Escape', async () => {
      await create();

      await click(rows()[1].querySelector('.rule-edit') as HTMLElement);
      await type('sender-block-subject', 'Newsletter');
      field('sender-block-subject').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle(fixture);
      const put = write('PUT');
      expect(put.request.url).toBe(`${URL}/${OTHER_ID}`);
      await answer(put, null, NO_CONTENT);
      await reload();

      await click(rows()[1].querySelector('.rule-edit') as HTMLElement);
      field('sender-block-subject').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await settle(fixture);

      expect(field('sender-block-editor')).toBeNull();
      http.expectNone((request) => request.method === 'PUT');
    });

    it('shows a twin rule at the field and keeps the editor open', async () => {
      await create();

      await click(rows()[0].querySelector('.rule-edit') as HTMLElement);
      expect(field('sender-block-subject').getAttribute('aria-invalid')).toBeNull();
      await click(field('sender-block-save'));
      await answer(write('PUT'), { errors: { SubjectPhrase: ['x'] } }, { status: 400, statusText: 'Bad Request' });

      expect(textOf(field('sender-block-subject-error'))).toBe('This rule already exists.');
      expect(field('sender-block-subject').getAttribute('aria-invalid')).toBe('true');
      expect(field('sender-block-editor')).not.toBeNull();
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('closes the editor, names the vanished rule and reloads the list for a 404', async () => {
      await create();

      await click(rows()[1].querySelector('.rule-edit') as HTMLElement);
      await click(field('sender-block-save'));
      await answer(write('PUT'), null, { status: 404, statusText: 'Not Found' });
      await reload([ADDRESS_RULE]);

      expect(field('sender-block-editor')).toBeNull();
      expect(textOf(field('sender-block-error'))).toContain('no longer exists');
      expect(rows().length).toBe(1);
    });
  });

  describe('deleting a rule', () => {
    it('sends a DELETE to the id at once, without a question, reloads the list and shows a toast', async () => {
      await create();

      await click(rows()[1].querySelector('.rule-remove') as HTMLElement);

      const remove = write('DELETE');
      expect(remove.request.url).toBe(`${URL}/${OTHER_ID}`);
      await answer(remove, null, NO_CONTENT);
      await reload([ADDRESS_RULE]);

      expect(rows().length).toBe(1);
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('names a session signed in with a recovery code for a 403', async () => {
      await create();

      await click(rows()[0].querySelector('.rule-remove') as HTMLElement);
      await answer(write('DELETE'), null, { status: 403, statusText: 'Forbidden' });

      expect(textOf(field('sender-block-error'))).toContain('recovery code');
      expect(rows().length).toBe(2);
    });
  });
});
