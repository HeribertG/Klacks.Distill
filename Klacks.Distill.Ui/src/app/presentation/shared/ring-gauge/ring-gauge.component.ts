// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A ring gauge: a grey track and an arc for the share, starting at the top and running clockwise, with a short value and
 * an optional small label in the centre. The colour comes from the tone (a class, so every theme sets it); the whole gauge
 * is one image with the description as its accessible name, the centre text is only for the eye.
 * @param fraction - The share of the ring to fill, 0..1 (clamped)
 * @param tone - The colour of the arc: info, ok, warning, danger or off
 * @param value - The short text in the centre, already translated (e.g. "64 %")
 * @param label - The small text under the value, already translated; null shows none
 * @param description - The accessible name of the gauge, already translated, a full sentence
 * @param spinning - The arc turns round (something runs now); it stands still when the browser asks for reduced motion
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { clampFraction } from '../../../domain/helpers/gauge-fraction.helper';
import { RingTone } from '../../../domain/models/dashboard/ring-tone.type';

const VIEW_BOX = '0 0 100 100';
const CENTRE = 50;
const RADIUS = 40;
const STROKE_WIDTH = 10;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;
const START_AT_TOP = `rotate(-90 ${CENTRE} ${CENTRE})`;
const TONE_CLASS_PREFIX = 'ring-gauge tone-';

@Component({
  selector: 'app-ring-gauge',
  template: `<div [class]="toneClass()" [class.spinning]="spinning()" role="img" [attr.aria-label]="description()">
    <svg [attr.viewBox]="viewBox" aria-hidden="true" focusable="false">
      <circle class="track" fill="none" [attr.cx]="centre" [attr.cy]="centre" [attr.r]="radius" [attr.stroke-width]="strokeWidth" />
      @if (shown() > 0) {
        <circle
          class="arc"
          fill="none"
          stroke-linecap="round"
          [attr.cx]="centre"
          [attr.cy]="centre"
          [attr.r]="radius"
          [attr.stroke-width]="strokeWidth"
          [attr.stroke-dasharray]="dash()"
          [attr.transform]="startAtTop"
        />
      }
    </svg>
    <span class="ring-centre" aria-hidden="true">
      <span class="ring-value">{{ value() }}</span>
      @if (label(); as text) {
        <span class="ring-label">{{ text }}</span>
      }
    </span>
  </div>`,
  styleUrl: './ring-gauge.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RingGaugeComponent {
  readonly fraction = input.required<number>();
  readonly tone = input.required<RingTone>();
  readonly value = input('');
  readonly label = input<string | null>(null);
  readonly description = input('');
  readonly spinning = input(false);

  protected readonly viewBox = VIEW_BOX;
  protected readonly centre = CENTRE;
  protected readonly radius = RADIUS;
  protected readonly strokeWidth = STROKE_WIDTH;
  protected readonly startAtTop = START_AT_TOP;

  protected readonly shown = computed(() => clampFraction(this.fraction()));
  protected readonly dash = computed(() => `${this.shown() * CIRCUMFERENCE} ${CIRCUMFERENCE}`);
  protected readonly toneClass = computed(() => `${TONE_CLASS_PREFIX}${this.tone()}`);
}
