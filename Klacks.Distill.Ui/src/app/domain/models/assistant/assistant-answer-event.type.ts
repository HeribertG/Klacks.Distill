// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a listener (the spoken reply) learns about the answer of the running turn: it begins, a piece of its text arrived
 * (as shown, so pseudonyms are already put back), it ended with done, or it was cut off (error, stop, lost connection, reset).
 */
export type AssistantAnswerEvent =
  | { readonly kind: 'begin' }
  | { readonly kind: 'text'; readonly text: string }
  | { readonly kind: 'end' }
  | { readonly kind: 'cancel' };
