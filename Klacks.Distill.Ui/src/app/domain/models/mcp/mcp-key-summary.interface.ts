// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One key of an external AI tool as the list shows it: never the key itself, only its last four characters.
 * @param id - The id of the key
 * @param label - The name the owner gave it
 * @param displaySuffix - The last four characters of the key
 * @param masking - Whether the tool sees placeholders (Masked) or real names (Unmasked); fixed when the key is created
 * @param accessMode - What the tool may do; only Read exists yet
 * @param state - Active, Expired or Revoked
 * @param createdUtc - When the key was created (UTC)
 * @param lastUsedUtc - When a tool used it last (UTC); null when never
 * @param expiresUtc - When it stops working (UTC)
 * @param revokedUtc - When it was revoked (UTC); null when it was not
 * @param callsLast30Days - How many calls the tool made with it in the last 30 days
 */
import { McpAccessMode } from './mcp-access-mode.type';
import { McpKeyState } from './mcp-key-state.type';
import { McpMasking } from './mcp-masking.type';

export interface McpKeySummary {
  readonly id: string;
  readonly label: string;
  readonly displaySuffix: string;
  readonly masking: McpMasking;
  readonly accessMode: McpAccessMode;
  readonly state: McpKeyState;
  readonly createdUtc: string;
  readonly lastUsedUtc: string | null;
  readonly expiresUtc: string;
  readonly revokedUtc: string | null;
  readonly callsLast30Days: number;
}
