// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { WAIT } from '../../../application/polling/wait.token';
import { settle } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { SearchInputComponent } from './search-input.component';

type Emission = ['value' | 'submit', string];

const DEBOUNCE_MS = 300;
const DEFAULT_PLACEHOLDER_KEY = 'search.placeholder';
const CUSTOM_PLACEHOLDER_KEY = 'header.search.notes';
const TRANSLATION_LANGUAGE = 'de';
const DEFAULT_PLACEHOLDER_TEXT = 'Suchen';
const CUSTOM_PLACEHOLDER_TEXT = 'Notizen suchen';
const MAX_LENGTH = 100;

describe('SearchInputComponent', () => {
  let fixture: ComponentFixture<SearchInputComponent>;
  let emissions: Emission[];
  let wait: ManualWait;

  const inputElement = (): HTMLInputElement => fixture.nativeElement.querySelector('input');
  const buttonElement = (): HTMLButtonElement => fixture.nativeElement.querySelector('button');

  const type = (text: string): void => {
    const input = inputElement();
    input.value = text;
    input.dispatchEvent(new Event('input'));
  };

  const pressEnter = (): void => {
    inputElement().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
  };

  const create = (withTranslations = false): void => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [SearchInputComponent],
      providers: [withTranslations ? englishTranslation() : importProvidersFrom(TranslateModule.forRoot()), { provide: WAIT, useValue: wait.wait }],
    });
    if (withTranslations) useEnglish();
    fixture = TestBed.createComponent(SearchInputComponent);
    emissions = [];
    fixture.componentInstance.valueChange.subscribe((value) => emissions.push(['value', value]));
    fixture.componentInstance.searchSubmit.subscribe((value) => emissions.push(['submit', value]));
    fixture.detectChanges();
  };

  describe('without translations', () => {
    beforeEach(() => create());

    it('emits valueChange only after the debounce delay', () => {
      type('Messe');

      expect(emissions).toEqual([]);
      expect(wait.requested).toEqual([DEBOUNCE_MS]);

      wait.elapse();

      expect(emissions).toEqual([['value', 'Messe']]);
    });

    it('restarts the delay on every keystroke and emits only the last value', () => {
      type('Me');
      type('Messe');

      expect(wait.pendingCount).toBe(1);

      wait.elapse();

      expect(emissions).toEqual([['value', 'Messe']]);
    });

    it('flushes the pending value before searchSubmit when Enter comes within the debounce delay', () => {
      type('Messe');
      pressEnter();

      expect(emissions).toEqual([
        ['value', 'Messe'],
        ['submit', 'Messe'],
      ]);
      expect(wait.pendingCount).toBe(0);
    });

    it('flushes a pending empty value before searchSubmit', () => {
      type('');
      pressEnter();

      expect(emissions).toEqual([
        ['value', ''],
        ['submit', ''],
      ]);
    });

    it('flushes the pending value when the search button is clicked', () => {
      type('Messe');
      buttonElement().click();

      expect(emissions).toEqual([
        ['value', 'Messe'],
        ['submit', 'Messe'],
      ]);
      expect(wait.pendingCount).toBe(0);
    });

    it('emits only searchSubmit when the debounced value was already emitted', () => {
      type('Messe');
      wait.elapse();
      pressEnter();

      expect(emissions).toEqual([
        ['value', 'Messe'],
        ['submit', 'Messe'],
      ]);
    });

    it('neither flushes nor submits while loading, shows the button disabled, and the debounced value still arrives', () => {
      fixture.componentRef.setInput('isLoading', true);
      fixture.detectChanges();

      type('Messe');
      pressEnter();
      buttonElement().click();

      expect(emissions).toEqual([]);
      expect(buttonElement().disabled).toBe(true);
      expect(buttonElement().classList).toContain('container-search-button-disabled');

      wait.elapse();

      expect(emissions).toEqual([['value', 'Messe']]);
    });

    it('disables the input and the button when disabled', async () => {
      fixture.componentRef.setInput('disabled', true);
      await settle(fixture);

      expect(inputElement().disabled).toBe(true);
      expect(buttonElement().disabled).toBe(true);
    });

    it('emits valueChange immediately when the debounce is disabled', () => {
      fixture.componentRef.setInput('debounceMs', 0);
      fixture.detectChanges();

      type('Messe');
      pressEnter();

      expect(wait.requested).toEqual([]);
      expect(emissions).toEqual([
        ['value', 'Messe'],
        ['submit', 'Messe'],
      ]);
    });

    it('drops a pending value when destroyed', () => {
      type('Messe');
      fixture.destroy();

      expect(wait.pendingCount).toBe(0);
      expect(emissions).toEqual([]);
    });

    it('limits the length of the input when a maximum is given', () => {
      expect(inputElement().hasAttribute('maxlength')).toBe(false);

      fixture.componentRef.setInput('maxLength', MAX_LENGTH);
      fixture.detectChanges();

      expect(inputElement().getAttribute('maxlength')).toBe(String(MAX_LENGTH));
    });

    it('carries no Klacksy target', () => {
      expect(fixture.nativeElement.querySelector('[data-klacksy-target]')).toBeNull();
    });

    it('shows the translated default placeholder once the translations arrive after the first render', () => {
      expect(inputElement().placeholder).toBe(DEFAULT_PLACEHOLDER_KEY);

      const translate = TestBed.inject(TranslateService);
      translate.setTranslation(TRANSLATION_LANGUAGE, { [DEFAULT_PLACEHOLDER_KEY]: DEFAULT_PLACEHOLDER_TEXT });
      translate.use(TRANSLATION_LANGUAGE);
      fixture.detectChanges();

      expect(inputElement().placeholder).toBe(DEFAULT_PLACEHOLDER_TEXT);
    });

    it('shows the translated custom placeholder once the translations arrive after the first render', () => {
      fixture.componentRef.setInput('placeholderKey', CUSTOM_PLACEHOLDER_KEY);
      fixture.detectChanges();

      expect(inputElement().placeholder).toBe(CUSTOM_PLACEHOLDER_KEY);

      const translate = TestBed.inject(TranslateService);
      translate.setTranslation(TRANSLATION_LANGUAGE, { [CUSTOM_PLACEHOLDER_KEY]: CUSTOM_PLACEHOLDER_TEXT });
      translate.use(TRANSLATION_LANGUAGE);
      fixture.detectChanges();

      expect(inputElement().placeholder).toBe(CUSTOM_PLACEHOLDER_TEXT);
    });
  });

  describe('with the app translations', () => {
    beforeEach(() => create(true));

    it('names the input by its aria-label key and the button by the search text', () => {
      fixture.componentRef.setInput('ariaLabelKey', CUSTOM_PLACEHOLDER_KEY);
      fixture.detectChanges();

      expect(inputElement().getAttribute('aria-label')).toBe('Search notes: sender, subject or text');
      expect(buttonElement().getAttribute('aria-label')).toBe('Search');
    });

    it('names the input by its placeholder when no aria-label key is given', () => {
      expect(inputElement().getAttribute('aria-label')).toBe('Search');
    });
  });
});
