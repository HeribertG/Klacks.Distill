// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BotPairingState } from '../../constants/owner-notifications.constants';

export type BotPairingStateName = (typeof BotPairingState)[keyof typeof BotPairingState];
