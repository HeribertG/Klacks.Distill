// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation label of a thread reply without the suffix the API appends to it (CHAT_THREAD_SUFFIX, the same text as
 * ChatSubject.ThreadSuffix of the API): exactly one suffix at the very end is removed, anything else stays as it is.
 * @param subject - The stored subject of a thread reply, possibly empty
 */
import { CHAT_THREAD_SUFFIX } from '../constants/chat-subject.constants';

export function threadLabelOf(subject: string): string {
  return subject.endsWith(CHAT_THREAD_SUFFIX) ? subject.slice(0, -CHAT_THREAD_SUFFIX.length) : subject;
}
