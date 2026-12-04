// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

declare const expandedExplanationsBrand: unique symbol;

export type ExpandedExplanationsValue = string & { readonly [expandedExplanationsBrand]: true };
