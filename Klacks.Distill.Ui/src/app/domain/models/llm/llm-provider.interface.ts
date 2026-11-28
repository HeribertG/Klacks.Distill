// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface LlmProvider {
  readonly providerId: string;
  readonly providerName: string;
  readonly baseUrl: string | null;
  readonly apiVersion: string | null;
  readonly priority: number;
  readonly requiresApiKey: boolean;
  readonly hasApiKey: boolean;
  readonly isEnabled: boolean;
}
