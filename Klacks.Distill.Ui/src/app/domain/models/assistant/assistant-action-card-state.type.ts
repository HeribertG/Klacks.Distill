// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where a card of an assistant action stands: waiting for the owner, carried out, nothing to change, cancelled (by the owner or by his
 * next message), replaced by a newer card, expired (5 minutes), not carried out (the card says why: changed meanwhile, a note no
 * longer visible, refused, failed),
 * or undone.
 */
export type AssistantActionCardState =
  | 'pending'
  | 'executed'
  | 'unchanged'
  | 'cancelled'
  | 'replaced'
  | 'expired'
  | 'changed-meanwhile'
  | 'target-gone'
  | 'refused'
  | 'failed'
  | 'undone';
