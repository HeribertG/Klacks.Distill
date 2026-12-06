// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The marks of the recovery way (security review 2026-12-06): a 403 with RECOVERY_RESTRICTED_HEADER = RECOVERY_RESTRICTED_VALUE means
 * the session was signed in with a recovery code and may not do this at all; a 202 with an effectiveUtc on a session route means the
 * change was only announced and may be done after the wait.
 */
export const RECOVERY_RESTRICTED_HEADER = 'X-Distill-Restricted';
export const RECOVERY_RESTRICTED_VALUE = 'recovery';
export const RECOVERY_WAY_ROUTE_PREFIX = '/api/session/';
