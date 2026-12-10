// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faPen, faPlus, faRotateRight, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';

export const SPEECH_GLOSSARY_ICONS = {
  add: faPlus,
  edit: faPen,
  remove: faTrash,
  save: faCheck,
  cancel: faXmark,
  refresh: faRotateRight,
} as const;
