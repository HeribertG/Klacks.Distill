// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a UTC timestamp from the API in short form (day, month and time; the year only when it is not the current one) in
 * the browser's time zone and the UI language. Language and current time are pipe arguments, so the text is rendered again
 * when the language changes.
 * @param value - ISO timestamp from the API
 * @param language - UI language
 * @param nowMs - The current time (ms since 1970)
 */
import { Pipe, PipeTransform } from '@angular/core';
import { formatShortTimestamp } from '../../../domain/helpers/date-format.helper';

@Pipe({ name: 'shortTimestamp' })
export class ShortTimestampPipe implements PipeTransform {
  transform(value: string | null, language: string, nowMs: number): string {
    return formatShortTimestamp(value, language, nowMs);
  }
}
