// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DecodedImage } from './decoded-image.interface';

export type DecodeOutcome = { readonly image: DecodedImage } | { readonly errorKey: string };
