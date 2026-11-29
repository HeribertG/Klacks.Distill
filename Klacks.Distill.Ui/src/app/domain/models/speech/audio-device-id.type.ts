// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

declare const audioDeviceIdBrand: unique symbol;

export type AudioDeviceId = string & { readonly [audioDeviceIdBrand]: true };
