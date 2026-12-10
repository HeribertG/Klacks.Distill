// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faArrowsRotate,
  faEnvelopeOpenText,
  faKey,
  faLink,
  faLock,
  faPalette,
  faPlugCircleCheck,
  faPlus,
  faRightToBracket,
  faRobot,
  faServer,
  faSliders,
  faTrash,
} from '@fortawesome/free-solid-svg-icons';

export const ACCOUNT_COMMAND_ICONS = {
  add: faPlus,
  addWithHelp: faRobot,
  test: faPlugCircleCheck,
  signIn: faRightToBracket,
  openLinks: faEnvelopeOpenText,
  renewToken: faKey,
  relink: faLink,
  restartHelper: faArrowsRotate,
  password: faLock,
  connection: faServer,
  mode: faSliders,
  appearance: faPalette,
  remove: faTrash,
} as const;
