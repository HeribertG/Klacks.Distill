// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether an account kind is a linked device (WhatsApp or Signal), and its network: WhatsApp or Signal, null for every other kind.
 * @param kind - The kind of the account
 */
import { LINKED_DEVICE_NETWORKS } from '../constants/linked-devices.constants';
import { LINKED_DEVICE_KINDS } from '../constants/source-kinds.constants';
import { SourceKind } from '../models/mailboxes/source-kind.type';
import { LinkedDeviceNetwork } from '../models/linked-devices/linked-device-network.type';

export function linkedDeviceNetworkOf(kind: SourceKind): LinkedDeviceNetwork | null {
  return LINKED_DEVICE_NETWORKS.find((network) => network === kind) ?? null;
}

export function isLinkedDeviceKind(kind: SourceKind | null | undefined): boolean {
  return kind !== null && kind !== undefined && LINKED_DEVICE_KINDS.includes(kind);
}
