// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faMagnifyingGlassMinus, faMagnifyingGlassPlus, faTrash } from '@fortawesome/free-solid-svg-icons';

export const PROFILE_PICTURE_ICONS = {
  remove: faTrash,
  zoomIn: faMagnifyingGlassPlus,
  zoomOut: faMagnifyingGlassMinus,
} as const;
