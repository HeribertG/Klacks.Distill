// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the WhatsApp/Signal dialog is opened for: a new account of a network (the dialog explains and asks first) or the re-link of a
 * stored account that needs one (the dialog asks only for the way to link, with the name shown in its title).
 */
import { LinkedDeviceNetwork } from '../../../../domain/models/linked-devices/linked-device-network.type';

export type LinkedDeviceLinkRequest =
  | { readonly mode: 'new'; readonly network: LinkedDeviceNetwork }
  | { readonly mode: 'relink'; readonly network: LinkedDeviceNetwork; readonly accountId: string; readonly displayName: string };
