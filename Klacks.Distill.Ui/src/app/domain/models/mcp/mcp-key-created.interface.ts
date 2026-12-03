// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer to creating a key: the fields of the list row and the key itself, which the API shows this once. Only the dialog that
 * created the key reads plainKey; nothing else keeps or passes it on.
 * @param id - The id of the key
 * @param label - The name the owner gave it
 * @param displaySuffix - The last four characters of the key
 * @param masking - Whether the tool sees placeholders (Masked) or real names (Unmasked)
 * @param accessMode - What the tool may do; only Read exists yet
 * @param createdUtc - When the key was created (UTC)
 * @param expiresUtc - When it stops working (UTC)
 * @param plainKey - The key, shown once
 */
import { McpAccessMode } from './mcp-access-mode.type';
import { McpMasking } from './mcp-masking.type';

export interface McpKeyCreated {
  readonly id: string;
  readonly label: string;
  readonly displaySuffix: string;
  readonly masking: McpMasking;
  readonly accessMode: McpAccessMode;
  readonly createdUtc: string;
  readonly expiresUtc: string;
  readonly plainKey: string;
}
