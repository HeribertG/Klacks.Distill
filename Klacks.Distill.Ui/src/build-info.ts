// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Build identity compiled into this bundle, as in the sister product. The committed values mark a development build;
 * a later step writes the real build key at build time. Until then the language files are always fetched with ?v=dev,
 * so a swapped build still needs Ctrl+F5.
 */
import { DEV_BUILD_KEY } from './app/domain/constants/build-info.constants';
import { BuildInfo } from './app/domain/models/build/build-info.interface';

export const BUILD_INFO_VALUE: BuildInfo = {
  version: '0.0.0',
  buildKey: DEV_BUILD_KEY,
};
