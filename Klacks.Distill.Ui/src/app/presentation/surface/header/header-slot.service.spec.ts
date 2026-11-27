// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TemplateRef } from '@angular/core';
import { HeaderSlotService } from './header-slot.service';

describe('HeaderSlotService', () => {
  const templateA = {} as TemplateRef<unknown>;
  const templateB = {} as TemplateRef<unknown>;

  it('is empty at the start, shows a template and clears it again', () => {
    const slot = new HeaderSlotService();
    expect(slot.template()).toBeNull();

    slot.show(templateA);
    expect(slot.template()).toBe(templateA);

    slot.clear(templateA);
    expect(slot.template()).toBeNull();
  });

  it('keeps the template of the next page when the previous page clears late', () => {
    const slot = new HeaderSlotService();
    slot.show(templateA);
    slot.show(templateB);

    slot.clear(templateA);

    expect(slot.template()).toBe(templateB);
  });
});
