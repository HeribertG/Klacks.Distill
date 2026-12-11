// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SLACK_KIND, TELEGRAM_KIND } from '../../../../domain/constants/source-kinds.constants';
import { StepBackSwitchKind } from './step-back-switch-kind.type';
import { StepBackSwitchTexts } from './step-back-switch-texts.interface';

export const STEP_BACK_SWITCH_TEXTS: Readonly<Record<StepBackSwitchKind, StepBackSwitchTexts>> = {
  read: {
    idPrefix: 'step-back-',
    labelKey: 'mailboxes.step-back.label',
    hintTitleKey: 'mailboxes.step-back.hint-title',
    hintKey: 'mailboxes.step-back.hint',
    explainTopic: 'read-state',
    hintKeyByKind: {
      [TELEGRAM_KIND]: 'mailboxes.step-back.hint-telegram',
      [SLACK_KIND]: 'mailboxes.step-back.hint-slack',
    },
  },
  answered: {
    idPrefix: 'step-back-answered-',
    labelKey: 'mailboxes.step-back-answered.label',
    hintTitleKey: 'mailboxes.step-back-answered.hint-title',
    hintKey: 'mailboxes.step-back-answered.hint',
    explainTopic: 'answered',
    hintKeyByKind: {
      [TELEGRAM_KIND]: 'mailboxes.step-back-answered.hint-telegram',
      [SLACK_KIND]: 'mailboxes.step-back-answered.hint-slack',
    },
  },
};
