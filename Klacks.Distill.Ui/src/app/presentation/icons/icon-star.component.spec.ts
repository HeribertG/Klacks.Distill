// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { IconStarComponent } from './icon-star.component';

describe('IconStarComponent', () => {
  const render = (filled: boolean, size?: number): SVGElement => {
    const fixture = TestBed.createComponent(IconStarComponent);
    fixture.componentRef.setInput('filled', filled);
    if (size !== undefined) fixture.componentRef.setInput('size', size);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector('svg') as SVGElement;
  };

  it('is an outline when not chosen and filled when chosen', () => {
    expect(render(false).querySelector('path')?.getAttribute('fill')).toBe('none');
    expect(render(true).querySelector('path')?.getAttribute('fill')).toBe('currentColor');
  });

  it('is decorative: hidden from screen readers and not focusable, with the size asked for', () => {
    const svg = render(false, 24);

    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.getAttribute('focusable')).toBe('false');
    expect(svg.getAttribute('width')).toBe('24');
    expect(svg.getAttribute('height')).toBe('24');
  });
});
