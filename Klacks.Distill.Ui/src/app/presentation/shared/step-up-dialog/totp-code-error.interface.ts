// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The message for a refused authenticator code of a protected change: its translation key and the values it shows. */
export interface TotpCodeError {
  readonly key: string;
  readonly params: Readonly<Record<string, number>>;
}