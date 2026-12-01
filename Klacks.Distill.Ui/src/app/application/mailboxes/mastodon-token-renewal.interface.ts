// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MastodonRefusal } from '../mastodon/mastodon-refusal.interface';

/**
 * What a renewal of a Mastodon key came to.
 * @param stored - True when the API accepted the new key
 * @param refusal - Why it was not stored; null when it was stored, and for a 401 (the sign-in page takes over)
 */
export interface MastodonTokenRenewal {
  readonly stored: boolean;
  readonly refusal: MastodonRefusal | null;
}
