// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RenewTelegramSignInRequest } from '../../domain/models/telegram/renew-telegram-sign-in-request.interface';
import { StartTelegramSignInRequest } from '../../domain/models/telegram/start-telegram-sign-in-request.interface';

export type TelegramSignInStart =
  | { readonly mode: 'new'; readonly body: StartTelegramSignInRequest }
  | { readonly mode: 'renew'; readonly accountId: string; readonly body: RenewTelegramSignInRequest };
