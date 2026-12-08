// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { IconFilterComponent } from './icon-filter.component';

describe('IconFilterComponent', () => {
  it('draws the funnel in the current colour, decorative, 22px by default and as large as asked', () => {
    TestBed.configureTestingModule({ imports: [IconFilterComponent] });
    const fixture = TestBed.createComponent(IconFilterComponent);
    fixture.detectChanges();
    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg') as SVGElement;
    const funnel = svg.querySelector('polygon');

    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.getAttribute('focusable')).toBe('false');
    expect(svg.getAttribute('width')).toBe('22');
    expect(funnel?.getAttribute('points')).toBe('22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3');
    expect(funnel?.getAttribute('stroke')).toBe('currentColor');
    expect(funnel?.getAttribute('fill')).toBe('currentColor');

    fixture.componentRef.setInput('size', 16);
    fixture.detectChanges();
    expect(svg.getAttribute('width')).toBe('16');
    expect(svg.getAttribute('height')).toBe('16');
  });
});
