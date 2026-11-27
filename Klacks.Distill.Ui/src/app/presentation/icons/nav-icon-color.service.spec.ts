// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ThemeService } from '../../application/preferences/theme.service';
import { NavIconColorService } from './nav-icon-color.service';

describe('NavIconColorService', () => {
  const style = document.createElement('style');

  beforeEach(() => {
    style.textContent = `
      :root { --iconStandartColor: #111111; --iconSelectedColor: #222222; }
      [data-theme='dark'] { --iconStandartColor: #333333; --iconSelectedColor: #444444; }
    `;
    document.head.appendChild(style);
    localStorage.clear();
  });

  afterEach(() => {
    style.remove();
    document.documentElement.removeAttribute('data-theme');
    localStorage.clear();
  });

  it('reads the standard and the selection colour of the theme in use', () => {
    TestBed.inject(ThemeService).setTheme('light');
    const colors = TestBed.inject(NavIconColorService);

    expect(colors.standardColor()).toBe('#111111');
    expect(colors.selectedColor()).toBe('#222222');
  });

  it('gives both colours of the new theme after a theme switch', () => {
    const theme = TestBed.inject(ThemeService);
    theme.setTheme('light');
    const colors = TestBed.inject(NavIconColorService);
    expect(colors.selectedColor()).toBe('#222222');

    theme.setTheme('dark');

    expect(colors.standardColor()).toBe('#333333');
    expect(colors.selectedColor()).toBe('#444444');
  });
});
