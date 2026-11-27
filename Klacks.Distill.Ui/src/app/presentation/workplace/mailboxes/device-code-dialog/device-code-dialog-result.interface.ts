// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MicrosoftSignInCompletion } from '../../../../domain/models/microsoft/microsoft-sign-in-completion.interface';

export interface DeviceCodeDialogResult {
  readonly completion: MicrosoftSignInCompletion;
  readonly testConnection: boolean;
}
