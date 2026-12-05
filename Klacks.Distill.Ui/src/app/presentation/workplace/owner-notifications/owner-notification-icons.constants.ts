// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCheck,
  faCircleCheck,
  faCircleExclamation,
  faComments,
  faLink,
  faLinkSlash,
  faPaperPlane,
  faRotateRight,
  faSpinner,
  faTrash,
  faXmark,
} from '@fortawesome/free-solid-svg-icons';

export const OWNER_NOTIFICATION_ICONS = {
  save: faCheck,
  confirm: faCheck,
  cancel: faXmark,
  connect: faLink,
  disconnect: faLinkSlash,
  remove: faTrash,
  test: faPaperPlane,
  refresh: faRotateRight,
  ready: faCircleCheck,
  problem: faCircleExclamation,
  loading: faSpinner,
  assistant: faComments,
} as const;
