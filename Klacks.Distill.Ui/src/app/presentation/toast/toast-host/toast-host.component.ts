// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the toasts of the ToastService in the top right corner of the window. Each toast hides itself after its own delay.
 * A toast with an action shows it as a button; a click removes the toast first and then runs the action once.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NgbToast } from '@ng-bootstrap/ng-bootstrap';
import { Toast } from '../toast.interface';
import { ToastService } from '../toast.service';

const DEFAULT_TOAST_DELAY_MS = 5000;

@Component({
  selector: 'app-toast-host',
  imports: [NgbToast],
  templateUrl: './toast-host.component.html',
  styleUrl: './toast-host.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToastHostComponent {
  private readonly toastService = inject(ToastService);

  readonly toasts = this.toastService.toasts;
  readonly defaultDelayMs = DEFAULT_TOAST_DELAY_MS;

  remove(toast: Toast): void {
    this.toastService.remove(toast);
  }

  act(toast: Toast): void {
    this.toastService.remove(toast);
    toast.action?.();
  }
}
