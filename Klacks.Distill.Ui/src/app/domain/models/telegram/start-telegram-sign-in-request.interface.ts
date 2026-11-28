// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface StartTelegramSignInRequest {
  readonly displayName: string;
  readonly apiId: string;
  readonly apiHash: string;
  readonly phoneNumber: string;
}
