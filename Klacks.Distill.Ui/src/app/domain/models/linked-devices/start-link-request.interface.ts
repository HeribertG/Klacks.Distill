// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LinkMethod } from './link-method.type';
import { LinkedDeviceNetwork } from './linked-device-network.type';

export interface StartLinkRequest {
  readonly network: LinkedDeviceNetwork;
  readonly method: LinkMethod;
  readonly phone?: string;
  readonly displayName?: string;
  readonly notBusinessConfirmed: boolean;
}
