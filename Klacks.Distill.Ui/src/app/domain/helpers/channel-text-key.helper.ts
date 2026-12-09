// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Takes a translation key the server named for the channel guide only when it is one of the guide's, one of the kind names' or one
 * of the explanations of a failure (connection test, code sign-in, linked device, last error); any other value becomes the fallback
 * key, so the server cannot make the page show an unrelated text.
 * @param key - The key from the server
 */
import { CHANNEL_SETUP_KEY_PREFIXES, CHANNEL_SETUP_TEXT_FALLBACK_KEY } from '../constants/channel-setup.constants';

export function channelTextKey(key: string | null | undefined): string {
  return typeof key === 'string' && CHANNEL_SETUP_KEY_PREFIXES.some((prefix) => key.startsWith(prefix)) ? key : CHANNEL_SETUP_TEXT_FALLBACK_KEY;
}
