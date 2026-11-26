// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a UTC timestamp from the API in the browser's time zone and the UI language. The language is a pipe argument, so
 * the text is rendered again when the language changes.
 */
import { Pipe, PipeTransform } from '@angular/core';
import { formatTimestamp } from '../../../domain/helpers/date-format.helper';

@Pipe({ name: 'timestamp' })
export class TimestampPipe implements PipeTransform {
  transform(value: string | null, language: string): string {
    return formatTimestamp(value, language);
  }
}
