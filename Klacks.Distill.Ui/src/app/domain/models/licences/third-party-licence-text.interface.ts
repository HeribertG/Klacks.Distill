// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ThirdPartyLicenceText {
  readonly id: number;
  readonly licence: string;
  readonly usedBy: readonly string[];
  readonly text: string;
}
