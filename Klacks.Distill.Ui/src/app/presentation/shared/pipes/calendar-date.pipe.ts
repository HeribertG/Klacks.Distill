// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a calendar date (yyyy-MM-dd, such as a deadline) in the UI language; the day never shifts with the time zone.
 */
import { Pipe, PipeTransform } from '@angular/core';
import { formatCalendarDate } from '../../../domain/helpers/date-format.helper';

@Pipe({ name: 'calendarDate' })
export class CalendarDatePipe implements PipeTransform {
  transform(value: string | null, language: string): string {
    return formatCalendarDate(value, language);
  }
}
