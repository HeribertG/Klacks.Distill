// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceKind } from '../mailboxes/source-kind.type';
import { SetupPlaybookFailure } from './setup-playbook-failure.interface';
import { SetupPlaybookFallback } from './setup-playbook-fallback.interface';
import { SetupPlaybookPick } from './setup-playbook-pick.interface';
import { SetupPlaybookStep } from './setup-playbook-step.interface';

export interface SetupPlaybookRun {
  readonly kind: SourceKind;
  readonly playbookKey: string;
  readonly name: string;
  readonly prepare: readonly string[];
  readonly step: SetupPlaybookStep | null;
  readonly nextTitle: string | null;
  readonly stepNumber: number;
  readonly stepCount: number;
  readonly finished: boolean;
  readonly picks: readonly SetupPlaybookPick[];
  readonly failure: SetupPlaybookFailure | null;
  readonly halted: boolean;
  readonly haltedAccountId: string | null;
  readonly fallback: SetupPlaybookFallback | null;
}
