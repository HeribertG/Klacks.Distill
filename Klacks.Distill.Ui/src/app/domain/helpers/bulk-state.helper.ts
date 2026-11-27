// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names the state of a stored bulk mail from the two flags the API sends: done when it is checked (whatever the other flag
 * says), waiting when it is judged important and not checked yet, else still to be checked by a later pass.
 * @param item - preChecked and promoted of the bulk mail
 */
import { BulkState } from '../models/messages/bulk-state.type';

export function bulkStateOf(item: { readonly preChecked: boolean; readonly promoted: boolean }): BulkState {
  if (item.preChecked) return 'done';
  return item.promoted ? 'waiting' : 'pending';
}
