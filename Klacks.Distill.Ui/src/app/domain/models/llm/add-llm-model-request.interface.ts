// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AddLlmModelRequest {
  readonly modelId: string;
  readonly modelName: string;
  readonly apiModelId: string;
  readonly providerId: string;
}
