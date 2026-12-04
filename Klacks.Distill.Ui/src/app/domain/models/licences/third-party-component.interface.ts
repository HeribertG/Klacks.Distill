// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ThirdPartyComponent {
  readonly name: string;
  readonly version: string;
  readonly licence: string;
  readonly textIds: readonly number[];
}
