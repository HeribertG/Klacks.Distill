// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows only the time of day of a UTC timestamp, in the browser's time zone and the UI language.
 */
import { Pipe, PipeTransform } from '@angular/core';
import { formatTime } from '../../../domain/helpers/date-format.helper';

@Pipe({ name: 'timeOfDay' })
export class TimeOfDayPipe implements PipeTransform {
  transform(value: string | null, language: string): string {
    return formatTime(value, language);
  }
}
