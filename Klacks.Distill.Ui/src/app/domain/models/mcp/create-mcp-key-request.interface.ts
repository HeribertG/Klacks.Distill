// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of creating a key. The access mode is not sent: it is Read, the API's default, because Distill does not offer another one yet.
 * @param label - The name of the key (1 to 60 characters)
 * @param masking - Masked (default) or Unmasked; chosen here and never changeable later
 */
import { McpMasking } from './mcp-masking.type';

export interface CreateMcpKeyRequest {
  readonly label: string;
  readonly masking: McpMasking;
}
