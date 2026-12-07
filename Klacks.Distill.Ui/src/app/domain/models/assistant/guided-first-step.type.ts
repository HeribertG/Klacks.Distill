// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { GreetingFirstStep } from './greeting-first-step.type';

export type GuidedFirstStep = Exclude<GreetingFirstStep, 'None'>;
