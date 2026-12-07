// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the first step of a greeting is one a welcome names (connect an AI, connect a first source). The reminder of the
 * channel guide is a first step too, but no welcome: the greeting stays the normal one and the reminder is shown under it.
 * @param step - The first step the API sent, undefined for an older API
 */
import { GreetingFirstStep } from '../models/assistant/greeting-first-step.type';
import { GuidedFirstStep } from '../models/assistant/guided-first-step.type';

export const isWelcomeStep = (step: GreetingFirstStep | undefined): step is GuidedFirstStep => step === 'ConnectAi' || step === 'ConnectSource';
