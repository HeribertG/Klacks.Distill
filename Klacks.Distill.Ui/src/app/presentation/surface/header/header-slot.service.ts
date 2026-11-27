// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A place in the top bar, next to the search, that the shown page may fill with a template of its own (the notes page puts
 * its filter menu there). The header stays free of page knowledge; the template keeps the context of the page that declares
 * it. A page shows its template while it lives and clears it when it ends; clearing only removes the same template, so a
 * page that ends late never removes the template of the page that followed it.
 * @param template - The template shown in the top bar; null when the shown page has none
 */
import { Injectable, signal, TemplateRef } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class HeaderSlotService {
  private readonly shown = signal<TemplateRef<unknown> | null>(null);

  readonly template = this.shown.asReadonly();

  show(template: TemplateRef<unknown>): void {
    this.shown.set(template);
  }

  clear(template: TemplateRef<unknown>): void {
    if (this.shown() === template) this.shown.set(null);
  }
}
