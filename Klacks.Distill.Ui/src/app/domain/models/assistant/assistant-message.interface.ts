// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One line of the transcript. content is the text as written: the page shows a line of the owner escaped and an answer with its
 * simple Markdown formatting built from text nodes, never as HTML.
 * @param key - Identifies the line in the list (the id of the history item, or a local counter for a line of this session)
 * @param createdUtc - When the line was written (UTC ISO 8601): the time the server stored for a history item, the time of this
 *   browser for a line of this session
 * @param withoutLookup - The answer holds a number although no skill ran in its turn (only known for answers of this session)
 * @param action - The action card this line shows instead of text (only for cards of this session)
 */
import { AssistantActionCard } from './assistant-action-card.interface';
import { AssistantRole } from './assistant-role.type';

export interface AssistantMessage {
  readonly key: string;
  readonly role: AssistantRole;
  readonly content: string;
  readonly createdUtc: string;
  readonly withoutLookup?: boolean;
  readonly action?: AssistantActionCard;
}
