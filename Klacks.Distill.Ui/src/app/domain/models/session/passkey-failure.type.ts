// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Why the browser part of a passkey ceremony ended without an answer: cancelled (the owner closed the prompt or it timed out),
 * unsupported (no WebAuthn in this browser), known (this device already holds a passkey of Distill), failed (anything else).
 */
export type PasskeyFailure = 'cancelled' | 'unsupported' | 'known' | 'failed';
