// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether Distill asks the source of an account kind for the read state and the answered flag of its notes (mail since F36, Telegram
 * and Slack since F37), so the account shows the two step-back switches.
 * @param kind - The kind of the account
 */
import { READ_STATE_KINDS } from '../constants/source-kinds.constants';
import { SourceKind } from '../models/mailboxes/source-kind.type';

export function asksReadState(kind: SourceKind | null | undefined): boolean {
  return kind !== null && kind !== undefined && READ_STATE_KINDS.includes(kind);
}
