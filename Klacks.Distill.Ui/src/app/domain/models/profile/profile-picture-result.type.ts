// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Outcome of a profile picture action: done, or not done with the i18n key of the text to show (null: say nothing, the
 * session interceptor already reacts).
 */
export type ProfilePictureResult = { readonly ok: true } | { readonly ok: false; readonly errorKey: string | null };
