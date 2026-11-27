// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The account name as code shows it (a toast, a dialog title): the resolved name (see accountName), or the translated
 * placeholder for a Slack workspace without a usable name. Templates use ShownAccountNamePipe for the same rule.
 * @param name - The resolved name; null when the account has none
 * @param translate - The translation service of the caller
 */
import { TranslateService } from '@ngx-translate/core';
import { SLACK_UNNAMED_KEY } from './slack-unnamed-key.constants';

export function shownAccountName(name: string | null, translate: TranslateService): string {
  return name ?? translate.instant(SLACK_UNNAMED_KEY);
}
