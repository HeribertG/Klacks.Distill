// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How the Microsoft sign-in dialog closed with a result (a dismiss has none).
 * @param completion - The finished sign-in; null when the owner only chose "do not ask again" in the setup prompt
 * @param testConnection - True when the owner asked for the connection test of a mailbox that could not be checked
 * @param followUp - What the owner chose about the open links in Outlook: set them up now (after a new mailbox), do not ask again, or nothing
 */
import { MicrosoftSignInCompletion } from '../../../domain/models/microsoft/microsoft-sign-in-completion.interface';
import { DeviceCodeFollowUp } from './device-code-follow-up.type';

export interface DeviceCodeDialogResult {
  readonly completion: MicrosoftSignInCompletion | null;
  readonly testConnection: boolean;
  readonly followUp: DeviceCodeFollowUp;
}
