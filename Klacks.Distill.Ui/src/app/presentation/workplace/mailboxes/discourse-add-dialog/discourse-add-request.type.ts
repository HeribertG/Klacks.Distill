// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Discourse dialog is opened for: a new forum (the dialog asks for it first) or the new connection of a stored account
 * (the dialog goes straight to the code, with the name shown in its title).
 */
export type DiscourseAddRequest =
  | { readonly mode: 'new' }
  | { readonly mode: 'renew'; readonly accountId: string; readonly displayName: string; readonly forum: string };
