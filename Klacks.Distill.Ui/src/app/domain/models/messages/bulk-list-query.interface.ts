// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface BulkListQuery {
  readonly waitingOnly: boolean;
  readonly search?: string;
  readonly page: number;
  readonly pageSize: number;
}
