// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StorageKeys } from '../../constants/storage-keys.constants';

export type StorageKey = (typeof StorageKeys)[keyof typeof StorageKeys];
