// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The source kinds as a runtime list, for checking a kind that comes from the server (the assistant's navigate event). The record
 * makes the list complete by type: a kind added to SourceKind does not compile here until it is listed. The API test
 * SourceKindUiMirrorTests keeps SourceKind equal to the API enum.
 * @param value - Any value read from the server
 */
import { SourceKind } from '../models/mailboxes/source-kind.type';

const KIND_SET: Readonly<Record<SourceKind, true>> = {
  Imap: true,
  Slack: true,
  Telegram: true,
  WhatsApp: true,
  Signal: true,
  Mastodon: true,
  Misskey: true,
  HackerNews: true,
  Discourse: true,
};

export const SOURCE_KINDS: readonly SourceKind[] = Object.keys(KIND_SET) as SourceKind[];

export const isSourceKind = (value: unknown): value is SourceKind =>
  typeof value === 'string' && (SOURCE_KINDS as readonly string[]).includes(value);
