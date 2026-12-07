// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { EntrySecret } from '../crypto/entry-secret.interface.js';

export type SecretLookup = { status: 'found'; entryId: string; secret: EntrySecret } | { status: 'locked' } | { status: 'refused' };
