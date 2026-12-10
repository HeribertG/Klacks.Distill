// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CONNECTION_TEST_KEYS } from './mailbox-text-keys.constants';
import { KNOWN_LAST_ERROR_KEYS } from './mailbox-state-keys.constants';

export const PROVIDER_PASSWORD_REJECTION_KEYS: Readonly<Record<string, string>> = {
  [CONNECTION_TEST_KEYS.AuthenticationFailed]: 'connection-test.kind.authentication-failed-provider',
  [KNOWN_LAST_ERROR_KEYS['AuthenticationException']]: 'last-error.login-failed-provider',
};
