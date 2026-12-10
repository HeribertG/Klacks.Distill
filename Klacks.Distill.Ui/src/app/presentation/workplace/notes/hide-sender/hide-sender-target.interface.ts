// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface HideSenderTarget {
  readonly messageRefId: string;
  readonly senderAddress: string;
  readonly offersDone: boolean;
  readonly knownService: boolean;
  readonly senderVerified: boolean;
}
