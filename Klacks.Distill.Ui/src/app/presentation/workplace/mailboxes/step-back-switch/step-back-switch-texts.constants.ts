// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StepBackSwitchKind } from './step-back-switch-kind.type';
import { StepBackSwitchTexts } from './step-back-switch-texts.interface';

export const STEP_BACK_SWITCH_TEXTS: Readonly<Record<StepBackSwitchKind, StepBackSwitchTexts>> = {
  read: {
    idPrefix: 'step-back-',
    labelKey: 'mailboxes.step-back.label',
    hintTitleKey: 'mailboxes.step-back.hint-title',
    hintKey: 'mailboxes.step-back.hint',
  },
  answered: {
    idPrefix: 'step-back-answered-',
    labelKey: 'mailboxes.step-back-answered.label',
    hintTitleKey: 'mailboxes.step-back-answered.hint-title',
    hintKey: 'mailboxes.step-back-answered.hint',
  },
};
