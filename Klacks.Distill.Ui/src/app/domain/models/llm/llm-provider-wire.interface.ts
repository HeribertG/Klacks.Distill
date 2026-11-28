// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmProvider } from './llm-provider.interface';

/**
 * A provider as GET /api/llm/providers lists it. An older API does not send apiVersion and priority yet, so both may be
 * missing; normalizeProvider fills them in.
 */
export type LlmProviderWire = Omit<LlmProvider, 'apiVersion' | 'priority'> & Partial<Pick<LlmProvider, 'apiVersion' | 'priority'>>;
