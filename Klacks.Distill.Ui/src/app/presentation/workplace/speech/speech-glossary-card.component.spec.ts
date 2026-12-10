// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechGlossary } from '../../../domain/models/speech/speech-glossary.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { SpeechGlossaryCardComponent } from './speech-glossary-card.component';

const URL = '/api/speech/glossary';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const OTHER_ID = '0b1f2e3d-4c5a-4c55-9a7e-6f1c2b8e1d2a';
const LIST: SpeechGlossary = {
  builtIn: [
    { term: 'Distill', mishearings: ['Distil'] },
    { term: 'Klacksy', mishearings: ['Klaxi'] },
  ],
  own: [
    { id: ID, term: 'Gasparoli', mishearings: ['Gasparolli', 'Gaspar Oli'] },
    { id: OTHER_ID, term: 'Hostpoint', mishearings: [] },
  ],
};
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SpeechGlossaryCardComponent', () => {
  let fixture: ComponentFixture<SpeechGlossaryCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (glossary: SpeechGlossary | null = LIST): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SpeechGlossaryCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechGlossaryCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    if (glossary === null) {
      http.expectOne(URL).flush(null, { status: 500, statusText: 'x' });
    } else {
      http.expectOne(URL).flush(glossary);
    }
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.entry-row'));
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
  const reload = async (glossary: SpeechGlossary = LIST): Promise<void> => {
    http.expectOne((request) => request.method === 'GET' && request.url === URL).flush(glossary);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('has the title, the intro, the built-in names in one line and the own entries', async () => {
      await create();

      expect(textOf(host.querySelector('h3#glossary-title'))).toBe('Name list');
      expect(textOf(field('glossary-intro'))).toContain('only as a whole word');
      expect(textOf(field('glossary-built-in'))).toBe('Built in: Distill, Klacksy');
      expect(rows().map((row) => [textOf(row.querySelector('.entry-term')), textOf(row.querySelector('.entry-mishearings'))])).toEqual([
        ['Gasparoli', 'Gasparolli, Gaspar Oli'],
        ['Hostpoint', ''],
      ]);
    });

    it('has no form and no save button', async () => {
      await create();

      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('button[type="submit"]')).toBeNull();
    });

    it('offers the commands as icons with a tooltip and an accessible name', async () => {
      await create();

      const commands = [field<HTMLButtonElement>('glossary-add'), rows()[0].querySelector<HTMLButtonElement>('.entry-edit'), rows()[0].querySelector<HTMLButtonElement>('.entry-remove')];
      expect(commands.map((button) => button?.getAttribute('aria-label'))).toEqual(['Add a name', 'Edit entry', 'Delete entry']);
      expect(commands.map((button) => button?.getAttribute('title'))).toEqual(['Add a name', 'Edit entry', 'Delete entry']);
      for (const button of commands) {
        expect(button?.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('says that there are no own entries yet and hides the built-in line when there are none', async () => {
      await create({ builtIn: [], own: [] });

      expect(textOf(field('glossary-empty'))).toBe('No names of your own yet.');
      expect(field('glossary-built-in')).toBeNull();
      expect(field('glossary-list')).toBeNull();
    });

    it('shows a load error with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('glossary-load-error'))).toBe('That did not work. Please try again.');
      expect(field<HTMLButtonElement>('glossary-add').disabled).toBe(true);

      await click(field('glossary-reload'));
      await reload();

      expect(field('glossary-load-error')).toBeNull();
      expect(rows().length).toBe(2);
    });

    it('shows the loading state in a live region', async () => {
      TestBed.configureTestingModule({
        imports: [SpeechGlossaryCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
      });
      useEnglish();
      http = TestBed.inject(HttpTestingController);
      fixture = TestBed.createComponent(SpeechGlossaryCardComponent);
      host = fixture.nativeElement as HTMLElement;
      await settle(fixture);

      const state = host.querySelector('.load-state');
      expect(state?.getAttribute('role')).toBe('status');
      expect(textOf(state)).toBe('Loading …');
      http.expectOne(URL).flush(LIST);
    });
  });

  describe('adding a name', () => {
    it('opens the editor, sends the trimmed name and the split mishearings, closes it and shows a toast', async () => {
      await create();

      const focus = vi.spyOn(HTMLInputElement.prototype, 'focus');
      await click(field('glossary-add'));
      expect(field('glossary-editor')).not.toBeNull();
      expect(focus.mock.contexts).toContain(field('glossary-term'));
      focus.mockRestore();
      await type('glossary-term', '  Heribert ');
      await type('glossary-mishearings', ' Heribär , , Herr Bert,');
      await click(field('glossary-save'));

      const post = write('POST');
      expect(post.request.url).toBe(URL);
      expect(post.request.body).toEqual({ term: 'Heribert', mishearings: ['Heribär', 'Herr Bert'] });
      expect(field<HTMLButtonElement>('glossary-save').disabled).toBe(true);

      await answer(post, { id: 'new-id', term: 'Heribert', mishearings: ['Heribär', 'Herr Bert'] }, { status: 201, statusText: 'Created' });
      await reload();

      expect(field('glossary-editor')).toBeNull();
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('saves with Enter and cancels with Escape', async () => {
      await create();

      await click(field('glossary-add'));
      await type('glossary-term', 'Heribert');
      field('glossary-term').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle(fixture);
      await answer(write('POST'), { id: 'x', term: 'Heribert', mishearings: [] }, { status: 201, statusText: 'Created' });
      await reload();

      await click(field('glossary-add'));
      field('glossary-term').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await settle(fixture);

      expect(field('glossary-editor')).toBeNull();
      http.expectNone((request) => request.method === 'POST');
    });

    it('refuses an empty name without a request', async () => {
      await create();

      await click(field('glossary-add'));
      await type('glossary-term', '   ');
      await click(field('glossary-save'));

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('glossary-term-error'))).toBe('Enter a name.');
      expect(field('glossary-term').getAttribute('aria-invalid')).toBe('true');
    });

    it('shows the fields the API names at the fields and keeps the editor open', async () => {
      await create();

      await click(field('glossary-add'));
      await type('glossary-term', 'Gasparoli');
      await click(field('glossary-save'));
      await answer(write('POST'), { errors: { Term: ['x'], Mishearings: ['y'] } }, { status: 400, statusText: 'Bad Request' });

      expect(textOf(field('glossary-term-error'))).toContain('already in the list');
      expect(textOf(field('glossary-mishearings-error'))).toContain('At most 10 mishearings');
      expect(field('glossary-term').getAttribute('aria-describedby')).toBe('glossary-term-error');
      expect(field('glossary-mishearings').getAttribute('aria-describedby')).toBe('glossary-mishearings-hint glossary-mishearings-error');
      expect(field('glossary-editor')).not.toBeNull();
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('names a full list for a 409', async () => {
      await create();

      await click(field('glossary-add'));
      await type('glossary-term', 'Heribert');
      await click(field('glossary-save'));
      await answer(write('POST'), null, { status: 409, statusText: 'Conflict' });

      expect(textOf(field('glossary-error'))).toContain('The name list is full');
      expect(field('glossary-editor')).not.toBeNull();
    });
  });

  describe('changing an entry', () => {
    it('opens the editor in the row with the stored values and sends a PUT to its id', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      expect(rows()[0].querySelector('#glossary-editor')).not.toBeNull();
      expect(field<HTMLInputElement>('glossary-term').value).toBe('Gasparoli');
      expect(field<HTMLInputElement>('glossary-mishearings').value).toBe('Gasparolli, Gaspar Oli');

      typeInto(field<HTMLInputElement>('glossary-mishearings'), 'Gasparolli');
      await settle(fixture);
      await click(field('glossary-save'));

      const put = write('PUT');
      expect(put.request.url).toBe(`${URL}/${ID}`);
      expect(put.request.body).toEqual({ term: 'Gasparoli', mishearings: ['Gasparolli'] });
      await answer(put, null, NO_CONTENT);
      await reload();

      expect(field('glossary-editor')).toBeNull();
    });

    it('closes the editor, names the vanished entry and reloads the list for a 404', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-edit') as HTMLElement);
      await click(field('glossary-save'));
      await answer(write('PUT'), null, { status: 404, statusText: 'Not Found' });
      await reload({ ...LIST, own: [LIST.own[0]] });

      expect(field('glossary-editor')).toBeNull();
      expect(textOf(field('glossary-error'))).toContain('no longer exists');
      expect(rows().length).toBe(1);
    });
  });

  describe('deleting an entry', () => {
    it('sends a DELETE to its id at once, reloads the list and shows a toast', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-remove') as HTMLElement);

      const remove = write('DELETE');
      expect(remove.request.url).toBe(`${URL}/${OTHER_ID}`);
      await answer(remove, null, NO_CONTENT);
      await reload({ ...LIST, own: [LIST.own[0]] });

      expect(rows().length).toBe(1);
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('names a failed delete for the whole card', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-remove') as HTMLElement);
      write('DELETE').error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(field('glossary-error'))).toContain('Distill does not answer');
    });
  });
});
