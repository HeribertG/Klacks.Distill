// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faEnvelopeOpenText, faKey, faLock, faPalette, faPlugCircleCheck, faPlus, faRightToBracket, faSliders, faTrash } from '@fortawesome/free-solid-svg-icons';

export const ACCOUNT_COMMAND_ICONS = {
  add: faPlus,
  test: faPlugCircleCheck,
  signIn: faRightToBracket,
  openLinks: faEnvelopeOpenText,
  renewToken: faKey,
  password: faLock,
  mode: faSliders,
  appearance: faPalette,
  remove: faTrash,
} as const;
