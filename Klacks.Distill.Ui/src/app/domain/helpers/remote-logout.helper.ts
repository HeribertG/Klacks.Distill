// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the header X-Distill-Remote-Logout of a removed Telegram account or a renewed Telegram sign-in: missing = "none" (mail,
 * Slack, a first sign-in), "done" = Distill ended its own session at Telegram, anything else = "failed". An unknown value counts
 * as failed on purpose, so the user is rather told once too often to look under Devices in Telegram.
 * @param value - The header value; null when the answer has none
 */
import { REMOTE_LOGOUT_DONE } from '../constants/remote-logout.constants';
import { RemoteLogout } from '../models/telegram/remote-logout.type';

export function remoteLogoutOf(value: string | null): RemoteLogout {
  if (value === null) return 'none';
  return value.trim() === REMOTE_LOGOUT_DONE ? 'done' : 'failed';
}
