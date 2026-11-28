// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DayNoteCount } from '../../../../domain/models/dashboard/day-note-count.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { DayBarChartComponent } from './day-bar-chart.component';

const DAYS: DayNoteCount[] = [
  { dayKey: '2026-11-24', count: null },
  { dayKey: '2026-11-25', count: 3 },
  { dayKey: '2026-11-26', count: 0 },
  { dayKey: '2026-11-27', count: 1 },
  { dayKey: '2026-11-28', count: 6 },
];

describe('DayBarChartComponent', () => {
  let fixture: ComponentFixture<DayBarChartComponent>;
  let host: HTMLElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({ imports: [DayBarChartComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(DayBarChartComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentRef.setInput('days', DAYS);
    fixture.componentRef.setInput('todayKey', '2026-11-28');
    fixture.componentRef.setInput('language', 'en');
    await settle(fixture);
  });

  it('draws a bar per day, names each in its title and highlights today with its number', () => {
    expect(host.querySelectorAll('.bar').length).toBe(3);
    expect(Array.from(host.querySelectorAll('svg title')).map((title) => textOf(title))).toEqual([
      '11/24: not counted',
      '11/25: 3 notes',
      '11/26: no notes',
      '11/27: 1 note',
      'today: 6 notes',
    ]);
    const today = host.querySelectorAll('.bar')[2];
    expect(today.classList.contains('today')).toBe(true);
    expect(textOf(host.querySelector('.bar-value'))).toBe('6');
  });

  it('scales the bars to the busiest day and rounds only their top', () => {
    const [three, , six] = Array.from(host.querySelectorAll('.bar')).map((bar) => bar.getAttribute('d') ?? '');
    expect(six).toMatch(/^M[\d.]+,140 V24 Q/);
    expect(three).toMatch(/^M[\d.]+,140 V84 Q/);
  });

  it('draws an unknown day as a dashed placeholder and a day without notes as a line on the baseline', () => {
    expect(host.querySelectorAll('.bar-unknown').length).toBe(1);
    expect(host.querySelector('.bar-empty')?.getAttribute('height')).toBe('1');
  });

  it('labels the first, the middle and the last day', () => {
    expect(Array.from(host.querySelectorAll('.axis-label')).map((label) => textOf(label))).toEqual(['11/24', '11/26', 'today']);
  });

  it('gives screen readers the numbers as a hidden table and hides the drawing', () => {
    expect(host.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    const rows = Array.from(host.querySelectorAll('table tbody tr')).map((row) => textOf(row));
    expect(rows).toEqual(['11/24 not counted', '11/25 3', '11/26 0', '11/27 1', 'today 6']);
    expect(host.querySelector('table')?.classList.contains('visually-hidden')).toBe(true);
  });
});
