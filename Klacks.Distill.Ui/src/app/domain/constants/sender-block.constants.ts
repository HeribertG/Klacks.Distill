// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ServiceAuthenticity } from '../models/notes/service-authenticity.type';
import { SenderBlockScope } from '../models/sender-block/sender-block-scope.type';

export const SenderBlockLimits = {
  SUBJECT_PHRASE_MAX_LENGTH: 100,
} as const;

export const SENDER_BLOCK_DOMAIN_SCOPE: SenderBlockScope = 'Domain';
export const SENDER_BLOCK_FORGED_AUTHENTICITY: ServiceAuthenticity = 'Failed';
export const SENDER_ADDRESS_DOMAIN_SEPARATOR = '@';
