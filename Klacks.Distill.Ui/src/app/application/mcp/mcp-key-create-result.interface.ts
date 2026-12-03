// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of creating a key: the created key (with its one-time key, for the caller only) or the i18n key of the refusal, or
 * that the session ended. The page service keeps none of it.
 * @param created - The created key; null when it was refused
 * @param errorKey - i18n key of the refusal; null when it worked or the session ended
 * @param sessionEnded - True when the API answered 401
 */
import { McpKeyCreated } from '../../domain/models/mcp/mcp-key-created.interface';

export interface McpKeyCreateResult {
  readonly created: McpKeyCreated | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
