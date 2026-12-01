// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IconArrowBackComponent } from './icon-arrow-back.component';
import { IconInboxComponent } from './icon-inbox.component';
import { IconListComponent } from './icon-list.component';

const ICONS: readonly (readonly [string, Type<{ size: () => number }>])[] = [
  ['inbox', IconInboxComponent],
  ['arrow-back', IconArrowBackComponent],
  ['list', IconListComponent],
];

describe('icons of the state tabs', () => {
  it.each(ICONS)('draws the %s icon in the current colour, decorative, 22px by default and as large as asked', (_name, icon) => {
    TestBed.configureTestingModule({ imports: [icon] });
    const fixture = TestBed.createComponent(icon);
    fixture.detectChanges();
    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg') as SVGElement;

    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.getAttribute('focusable')).toBe('false');
    expect(svg.getAttribute('width')).toBe('22');
    expect(svg.querySelector('g')?.getAttribute('stroke')).toBe('currentColor');
    expect(svg.querySelectorAll('path').length).toBeGreaterThan(1);

    fixture.componentRef.setInput('size', 16);
    fixture.detectChanges();
    expect(svg.getAttribute('width')).toBe('16');
    expect(svg.getAttribute('height')).toBe('16');
  });
});
