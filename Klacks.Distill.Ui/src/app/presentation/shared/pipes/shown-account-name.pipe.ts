// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a resolved account name (see accountName) as it is, or, when it is null, the translated placeholder for a Slack
 * workspace without a usable name. The placeholder goes through a TranslatePipe of its own, so it follows a language switch
 * and the loading of the language file exactly like `| translate` in a template. A name is never translated.
 */
import { ChangeDetectorRef, inject, OnDestroy, Pipe, PipeTransform } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SLACK_UNNAMED_KEY } from '../account-name/slack-unnamed-key.constants';

@Pipe({ name: 'shownAccountName', pure: false })
export class ShownAccountNamePipe implements PipeTransform, OnDestroy {
  private readonly placeholder = new TranslatePipe(inject(TranslateService), inject(ChangeDetectorRef));

  transform(name: string | null): string {
    if (name !== null) return name;
    const text: unknown = this.placeholder.transform(SLACK_UNNAMED_KEY);
    return typeof text === 'string' ? text : SLACK_UNNAMED_KEY;
  }

  ngOnDestroy(): void {
    this.placeholder.ngOnDestroy();
  }
}
