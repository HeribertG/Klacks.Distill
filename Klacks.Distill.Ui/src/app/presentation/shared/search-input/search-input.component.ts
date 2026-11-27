// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reusable search/filter input field with optional search button.
 * Handles plain client-side filters as well as submit-on-enter style searches.
 * @param placeholderKey - i18n key for the placeholder text
 * @param ariaLabelKey - i18n key of the accessible name of the input; the placeholder key when empty
 * @param value - The current search string (two-way bindable via [(value)])
 * @param showButton - Show the search submit button (defaults to true)
 * @param disabled - Disable the input
 * @param buttonDisabled - Disable only the search button
 * @param isLoading - Visual loading state for the search button
 * @param debounceMs - Debounce delay in ms for valueChange; a submit emits the pending value before searchSubmit
 * @param inputId - Optional id for the underlying input element
 * @param maxLength - Optional maximum number of characters of the input
 */
import { ChangeDetectionStrategy, Component, inject, Input, input, OnDestroy, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faSearch } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import { WAIT } from '../../../application/polling/wait.token';

const DEFAULT_PLACEHOLDER_KEY = 'search.placeholder';
const DEFAULT_DEBOUNCE_MS = 300;

@Component({
  selector: 'app-search-input',
  templateUrl: './search-input.component.html',
  styleUrl: './search-input.component.scss',
  imports: [FormsModule, TranslateModule, FontAwesomeModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchInputComponent implements OnDestroy {
  private readonly wait = inject(WAIT);

  readonly defaultPlaceholderKey = DEFAULT_PLACEHOLDER_KEY;

  readonly placeholderKey = input(DEFAULT_PLACEHOLDER_KEY);
  readonly ariaLabelKey = input('');
  @Input() value = '';
  readonly showButton = input(true);
  readonly disabled = input(false);
  readonly buttonDisabled = input(false);
  readonly isLoading = input(false);
  readonly debounceMs = input(DEFAULT_DEBOUNCE_MS);
  readonly inputId = input('');
  readonly maxLength = input<number | null>(null);

  readonly valueChange = output<string>();
  readonly searchSubmit = output<string>();

  faSearch = faSearch;

  private pendingValue: string | null = null;
  private debounceSub: Subscription | null = null;

  ngOnDestroy(): void {
    this.cancelPending();
  }

  get buttonId(): string | null {
    const inputId = this.inputId();
    return inputId ? `${inputId}-button` : null;
  }

  get labelKey(): string {
    return this.ariaLabelKey() || this.placeholderKey() || DEFAULT_PLACEHOLDER_KEY;
  }

  onModelChange(next: string): void {
    this.value = next;
    if (this.debounceMs() > 0) {
      this.scheduleDebounced(next);
      return;
    }
    this.valueChange.emit(next);
  }

  onSubmit(): void {
    if (this.disabled() || this.buttonDisabled() || this.isLoading()) return;
    this.flushPending();
    this.searchSubmit.emit(this.value);
  }

  private scheduleDebounced(next: string): void {
    this.cancelPending();
    this.pendingValue = next;
    this.debounceSub = this.wait(this.debounceMs()).subscribe(() => this.flushPending());
  }

  private flushPending(): void {
    const pending = this.pendingValue;
    this.cancelPending();
    if (pending !== null) {
      this.valueChange.emit(pending);
    }
  }

  private cancelPending(): void {
    this.debounceSub?.unsubscribe();
    this.debounceSub = null;
    this.pendingValue = null;
  }
}
