// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

declare const seenUntilBrand: unique symbol;

export type SeenUntilTimestamp = string & { readonly [seenUntilBrand]: true };
