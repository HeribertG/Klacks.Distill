// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Core toast management service that maintains the toast list. Texts are shown exactly as given: the caller passes the
 * already translated text (translate.instant(KEY)). The list is emptied when the session becomes signed out, because a toast
 * can carry a mailbox name.
 * @param toasts - Array of active toast notifications
 * @param show - Adds a new toast unless an identical text is already shown
 * @param showSuccess - Shows a short-lived success toast with the given text
 * @param showError - Shows a longer-lived error toast with the given text
 * @param showAction - Shows a toast with one action button (already translated text); it replaces a toast with the same
 * text, so a second "done" in a row keeps its own undo
 * @param remove - Removes a toast from display
 */

import { effect, inject, Injectable, signal, untracked } from '@angular/core';
import { SessionService } from '../../application/session/session.service';
import { SessionState } from '../../domain/models/session/session-state.type';
import { Toast } from './toast.interface';

const SUCCESS_TOAST_CLASS = 'bg-success text-light';
const ERROR_TOAST_CLASS = 'bg-danger text-light';
const ACTION_TOAST_CLASS = 'bg-dark text-light';
const SUCCESS_TOAST_DELAY_MS = 3000;
const ERROR_TOAST_DELAY_MS = 8000;
const SESSION_ENDED: SessionState = 'SignedOut';

@Injectable({
  providedIn: 'root',
})
export class ToastService {
  private idCounter = 0;

  readonly toasts = signal<Toast[]>([]);

  constructor() {
    const session = inject(SessionService);
    effect(() => {
      if (session.state() === SESSION_ENDED) untracked(() => this.toasts.set([]));
    });
  }

  show(textOrTpl: string, options: Partial<Toast> = {}): Toast | null {
    if (textOrTpl === '') return null;

    if (this.findToast(textOrTpl)) return null;

    const toast: Toast = {
      id: `toast_${++this.idCounter}_${Date.now()}`,
      textOrTpl,
      ...options,
    };

    this.toasts.update(arr => [...arr, toast]);
    return toast;
  }

  showSuccess(text: string): void {
    this.show(text, { classname: SUCCESS_TOAST_CLASS, delay: SUCCESS_TOAST_DELAY_MS });
  }

  showError(text: string): void {
    this.show(text, { classname: ERROR_TOAST_CLASS, delay: ERROR_TOAST_DELAY_MS });
  }

  showAction(text: string, actionText: string, action: () => void, delay: number): Toast | null {
    this.remove(this.toasts().find((toast) => toast.textOrTpl === text));
    return this.show(text, { classname: ACTION_TOAST_CLASS, delay, actionText, action });
  }

  remove(toast: Toast | undefined): void {
    if (!toast) return;
    this.toasts.update(arr => arr.filter((t) => t.id !== toast.id));
  }

  findToast(text: string): boolean {
    return this.toasts().some((t) => t.textOrTpl === text);
  }
}
