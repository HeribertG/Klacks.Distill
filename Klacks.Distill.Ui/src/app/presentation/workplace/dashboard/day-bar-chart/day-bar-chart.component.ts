// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Bar chart of the notes per day of the dashboard: one bar per local calendar day, the oldest left, today right and
 * highlighted with its number above it; the bars are scaled to the busiest known day, have a rounded top and a title
 * ("27.11.: 6 Notizen"); a day without notes is a thin line on the baseline, a day the data says nothing about is a faint
 * dashed placeholder. The first, the middle and the last day are labelled. The drawing is for the eye; a visually hidden
 * table gives the same numbers to screen readers.
 * @param days - The notes per day, the oldest first; count null means unknown
 * @param todayKey - The local calendar day of today (yyyy-MM-dd)
 * @param language - The UI language, for the day labels
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { formatDayMonth } from '../../../../domain/helpers/date-format.helper';
import { DayNoteCount } from '../../../../domain/models/dashboard/day-note-count.interface';
import { DAY_BAR_TITLE_KEYS, DAY_CHART_GEOMETRY as G } from './day-bar-chart.constants';
import { DayBar } from './day-bar.interface';

const MIDDLE_DIVISOR = 2;
const SINGLE = 1;

const titleKeyOf = (count: number | null): string => {
  if (count === null) return DAY_BAR_TITLE_KEYS.unknown;
  if (count === 0) return DAY_BAR_TITLE_KEYS.none;
  return count === SINGLE ? DAY_BAR_TITLE_KEYS.one : DAY_BAR_TITLE_KEYS.many;
};

const roundedTopPath = (x: number, top: number, width: number): string => {
  const radius = Math.min(G.cornerRadius, G.baseline - top, width / MIDDLE_DIVISOR);
  return [
    `M${x},${G.baseline}`,
    `V${top + radius}`,
    `Q${x},${top} ${x + radius},${top}`,
    `H${x + width - radius}`,
    `Q${x + width},${top} ${x + width},${top + radius}`,
    `V${G.baseline}`,
    'Z',
  ].join(' ');
};

@Component({
  selector: 'app-day-bar-chart',
  imports: [TranslateModule],
  templateUrl: './day-bar-chart.component.html',
  styleUrl: './day-bar-chart.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DayBarChartComponent {
  readonly days = input.required<readonly DayNoteCount[]>();
  readonly todayKey = input.required<string>();
  readonly language = input.required<string>();

  protected readonly geometry = G;
  protected readonly viewBox = `0 0 ${G.width} ${G.height}`;

  protected readonly bars = computed<DayBar[]>(() => {
    const days = this.days();
    const slot = (G.plotRight - G.plotLeft) / Math.max(days.length, SINGLE);
    const width = slot * G.barShare;
    const plotHeight = G.baseline - G.plotTop;
    const highest = Math.max(SINGLE, ...days.map((day) => day.count ?? 0));
    const middle = Math.floor((days.length - SINGLE) / MIDDLE_DIVISOR);
    return days.map((day, index) => {
      const x = G.plotLeft + index * slot + (slot - width) / MIDDLE_DIVISOR;
      const height = this.heightOf(day.count, highest, plotHeight);
      const top = G.baseline - height;
      return {
        dayKey: day.dayKey,
        count: day.count,
        today: day.dayKey === this.todayKey(),
        dateLabel: formatDayMonth(day.dayKey, this.language()),
        titleKey: titleKeyOf(day.count),
        path: day.count === null || day.count === 0 ? '' : roundedTopPath(x, top, width),
        centreX: x + width / MIDDLE_DIVISOR,
        topY: top,
        axisLabel: index === 0 || index === middle || index === days.length - SINGLE,
        x,
        width,
        height,
      };
    });
  });

  private heightOf(count: number | null, highest: number, plotHeight: number): number {
    if (count === null) return G.unknownBarHeight;
    if (count === 0) return G.emptyBarHeight;
    return (count / highest) * plotHeight;
  }
}
