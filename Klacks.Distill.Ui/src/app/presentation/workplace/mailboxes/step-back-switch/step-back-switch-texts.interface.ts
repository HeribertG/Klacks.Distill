// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ExplainTopic } from '../../../../domain/models/assistant/explain-topic.type';
import { SourceKind } from '../../../../domain/models/mailboxes/source-kind.type';

export interface StepBackSwitchTexts {
  readonly idPrefix: string;
  readonly labelKey: string;
  readonly hintTitleKey: string;
  readonly hintKey: string;
  readonly hintKeyByKind: Readonly<Partial<Record<SourceKind, string>>>;
  readonly explainTopic: ExplainTopic;
}
