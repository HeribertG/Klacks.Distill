// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceProcessingMode } from '../../../domain/models/mailboxes/source-processing-mode.type';

export const PROCESSING_MODE_ROW_KEYS: Readonly<Record<SourceProcessingMode, string>> = {
  Distill: 'mailboxes.mode.distill',
  NotifyOnly: 'mailboxes.mode.notify-only',
};

export const TELEGRAM_PROCESSING_MODE_ROW_KEYS: Readonly<Record<SourceProcessingMode, string>> = {
  Distill: 'mailboxes.mode.telegram-distill',
  NotifyOnly: 'mailboxes.mode.telegram',
};
