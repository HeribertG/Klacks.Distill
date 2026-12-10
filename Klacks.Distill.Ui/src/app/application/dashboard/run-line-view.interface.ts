// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface RunLineView {
  readonly key: string;
  readonly params: Readonly<Record<string, string | number>>;
}
