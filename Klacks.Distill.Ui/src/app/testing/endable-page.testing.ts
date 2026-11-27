// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test double for the lifetime of the page "Postfächer": provides the real MailboxesPageService from an injector of its own,
 * which a spec can destroy to simulate that the page ended (browser back) while a dialog of that page is still open.
 */
import { createEnvironmentInjector, EnvironmentInjector, FactoryProvider, inject } from '@angular/core';
import { MailboxesPageService } from '../application/mailboxes/mailboxes-page.service';

export class EndablePage {
  private injector: EnvironmentInjector | null = null;

  readonly provider: FactoryProvider = {
    provide: MailboxesPageService,
    useFactory: (): MailboxesPageService => {
      this.injector = createEnvironmentInjector([MailboxesPageService], inject(EnvironmentInjector));
      return this.injector.get(MailboxesPageService);
    },
  };

  end(): void {
    this.injector?.destroy();
    this.injector = null;
  }
}
