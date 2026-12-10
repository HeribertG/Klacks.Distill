// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RingTone } from '../../../domain/models/dashboard/ring-tone.type';
import { textOf } from '../../../testing/dom.testing';
import { RingGaugeComponent } from './ring-gauge.component';

const CIRCUMFERENCE = 2 * Math.PI * 40;

describe('RingGaugeComponent', () => {
  let fixture: ComponentFixture<RingGaugeComponent>;
  let host: HTMLElement;

  const render = (fraction: number, tone: RingTone, label: string | null = null): void => {
    fixture.componentRef.setInput('fraction', fraction);
    fixture.componentRef.setInput('tone', tone);
    fixture.componentRef.setInput('value', '64 %');
    fixture.componentRef.setInput('label', label);
    fixture.componentRef.setInput('description', '64 % of the daily budget used');
    fixture.detectChanges();
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [RingGaugeComponent] });
    fixture = TestBed.createComponent(RingGaugeComponent);
    host = fixture.nativeElement as HTMLElement;
  });

  it('is one image named by its description, with the centre text hidden from screen readers', () => {
    render(0.64, 'ok', 'today');

    const gauge = host.querySelector('[role="img"]');
    expect(gauge?.getAttribute('aria-label')).toBe('64 % of the daily budget used');
    expect(gauge?.classList.contains('tone-ok')).toBe(true);
    expect(host.querySelector('.ring-centre')?.getAttribute('aria-hidden')).toBe('true');
    expect(textOf(host.querySelector('.ring-value'))).toBe('64 %');
    expect(textOf(host.querySelector('.ring-label'))).toBe('today');
  });

  it('fills the share of the ring and clamps it to the whole ring', () => {
    render(0.25, 'warning');
    expect(host.querySelector('.arc')?.getAttribute('stroke-dasharray')).toBe(`${0.25 * CIRCUMFERENCE} ${CIRCUMFERENCE}`);
    expect(host.querySelector('.ring-label')).toBeNull();

    render(3, 'danger');
    expect(host.querySelector('.arc')?.getAttribute('stroke-dasharray')).toBe(`${CIRCUMFERENCE} ${CIRCUMFERENCE}`);
  });

  it('draws only the track for an empty share', () => {
    render(0, 'off');

    expect(host.querySelector('.track')).not.toBeNull();
    expect(host.querySelector('.arc')).toBeNull();
  });

  it('turns only while told to spin, and keeps its tone class', () => {
    render(0.25, 'info');
    const gauge = (): Element | null => host.querySelector('[role="img"]');
    expect(gauge()?.classList.contains('spinning')).toBe(false);

    fixture.componentRef.setInput('spinning', true);
    fixture.detectChanges();
    expect(gauge()?.classList.contains('spinning')).toBe(true);
    expect(gauge()?.classList.contains('tone-info')).toBe(true);

    fixture.componentRef.setInput('spinning', false);
    fixture.detectChanges();
    expect(gauge()?.classList.contains('spinning')).toBe(false);
  });
});
